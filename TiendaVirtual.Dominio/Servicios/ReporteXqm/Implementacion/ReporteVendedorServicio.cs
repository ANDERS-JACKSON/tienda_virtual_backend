using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Modelo.VentaXqm;
using TiendaVirtual.Dominio.Servicios.VendedorXqm;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.ReporteXqm;

namespace TiendaVirtual.Dominio.Servicios.ReporteXqm.Implementacion
{
    public class ReporteVendedorServicio : IReporteVendedorServicio
    {
        private static readonly CultureInfo CulturaPe = new("es-PE");

        private readonly TiendaVirtualDbContext _context;
        private readonly ILogger<ReporteVendedorServicio> _logger;

        public ReporteVendedorServicio(
            TiendaVirtualDbContext context,
            ILogger<ReporteVendedorServicio> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<ResultadoOperacion<ReporteVendedorEscritorioDto>> EscritorioAsync(
            Guid usuarioId, string? filtro = "mes")
        {
            try
            {
                var vendedor = await _context.Vendedores.AsNoTracking()
                    .FirstOrDefaultAsync(v => v.UsuarioId == usuarioId);
                if (vendedor == null)
                    return ResultadoOperacion<ReporteVendedorEscritorioDto>.SetError(
                        "No tienes perfil de vendedor.");

                var porAnio = string.Equals(filtro, "anio", StringComparison.OrdinalIgnoreCase);
                var ahora = DateTime.UtcNow;
                var actual = porAnio
                    ? PeriodoAnio(ahora.Year)
                    : PeriodoMes(ahora.Year, ahora.Month);
                var anterior = porAnio
                    ? PeriodoAnio(ahora.Year - 1)
                    : PeriodoMes(actual.Desde.AddMonths(-1).Year, actual.Desde.AddMonths(-1).Month);

                var ingresosTotales = await PedidosPagados(vendedor.VendedorId)
                    .SumAsync(s => (decimal?)s.MontoVendedor) ?? 0;
                var pedidosPagados = await PedidosPagados(vendedor.VendedorId).CountAsync();
                var productosActivos = await VendedorMetricasHelper.ContarProductosActivosAsync(
                    _context, vendedor.VendedorId);
                var calificacion = await VendedorMetricasHelper.ObtenerCalificacionPromedioAsync(
                    _context, vendedor.VendedorId);

                var puntosActual = await SerieVentasAsync(vendedor.VendedorId, actual, porAnio);
                var puntosAnterior = await SerieVentasAsync(vendedor.VendedorId, anterior, porAnio);
                var puntos = new List<ReporteEscritorioPuntoDto>(puntosActual.Count);
                for (var i = 0; i < puntosActual.Count; i++)
                {
                    puntos.Add(new ReporteEscritorioPuntoDto
                    {
                        Etiqueta = puntosActual[i].Etiqueta,
                        Actual = puntosActual[i].Monto,
                        Anterior = i < puntosAnterior.Count ? puntosAnterior[i].Monto : 0
                    });
                }

                var categorias = await VentasPorCategoriaAsync(vendedor.VendedorId, actual);

                return ResultadoOperacion<ReporteVendedorEscritorioDto>.SetExito(
                    new ReporteVendedorEscritorioDto
                    {
                        PeriodoEtiqueta = actual.Etiqueta,
                        IngresosTotales = Math.Round(ingresosTotales, 2, MidpointRounding.AwayFromZero),
                        PedidosPagados = pedidosPagados,
                        ProductosActivos = productosActivos,
                        CalificacionPromedio = calificacion,
                        Ventas = new ReporteEscritorioVentasDto
                        {
                            EtiquetaActual = actual.Etiqueta,
                            EtiquetaAnterior = "Periodo anterior",
                            Comparacion = "Comparado con " + anterior.Etiqueta.ToLowerInvariant(),
                            Puntos = puntos
                        },
                        VentasPorCategoria = categorias
                    });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ReporteVendedorServicio.EscritorioAsync");
                return ResultadoOperacion<ReporteVendedorEscritorioDto>.SetError(
                    "Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        private IQueryable<Suborden> PedidosPagados(int vendedorId) =>
            _context.Subordenes.AsNoTracking().Where(s =>
                s.VendedorId == vendedorId &&
                s.Estado != TipoEstadoSuborden.Cancelada &&
                s.Orden.Estado != TipoEstadoOrden.PendientePago &&
                s.Orden.Estado != TipoEstadoOrden.Cancelada);

        private async Task<List<(string Etiqueta, decimal Monto)>> SerieVentasAsync(
            int vendedorId, Periodo p, bool porAnio)
        {
            var filas = await PedidosPagados(vendedorId)
                .Where(s => s.Orden.Fecha >= p.Desde && s.Orden.Fecha < p.HastaExclusivo)
                .Select(s => new { s.Orden.Fecha, s.MontoVendedor })
                .ToListAsync();

            if (porAnio)
            {
                var porMes = filas
                    .GroupBy(f => f.Fecha.Month)
                    .ToDictionary(g => g.Key, g => g.Sum(x => x.MontoVendedor));
                var serie = new List<(string, decimal)>(12);
                for (var mes = 1; mes <= 12; mes++)
                {
                    var fecha = new DateTime(p.Desde.Year, mes, 1, 0, 0, 0, DateTimeKind.Utc);
                    porMes.TryGetValue(mes, out var monto);
                    serie.Add((fecha.ToString("MMM", CulturaPe), monto));
                }
                return serie;
            }

            var porDia = filas
                .GroupBy(f => f.Fecha.Date)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.MontoVendedor));
            var dias = Math.Max(1, (int)(p.HastaExclusivo - p.Desde).TotalDays);
            var diaria = new List<(string, decimal)>(dias);
            var cursor = p.Desde.Date;
            for (var i = 0; i < dias; i++)
            {
                porDia.TryGetValue(cursor, out var monto);
                diaria.Add((cursor.Day.ToString("00"), monto));
                cursor = cursor.AddDays(1);
            }
            return diaria;
        }

        private async Task<List<ReporteCategoriaDto>> VentasPorCategoriaAsync(int vendedorId, Periodo p)
        {
            var filas = await _context.ItemsOrden.AsNoTracking()
                .Where(i =>
                    i.Suborden.VendedorId == vendedorId &&
                    i.Suborden.Estado != TipoEstadoSuborden.Cancelada &&
                    i.Suborden.Orden.Estado != TipoEstadoOrden.PendientePago &&
                    i.Suborden.Orden.Estado != TipoEstadoOrden.Cancelada &&
                    i.Suborden.Orden.Fecha >= p.Desde &&
                    i.Suborden.Orden.Fecha < p.HastaExclusivo)
                .Select(i => new
                {
                    CategoriaId = i.Variante != null ? i.Variante.Producto.CategoriaId : 0,
                    Nombre = i.Variante != null && i.Variante.Producto.Categoria != null
                        ? i.Variante.Producto.Categoria.Nombre
                        : "Sin categoría",
                    i.Cantidad,
                    i.TotalLinea
                })
                .ToListAsync();

            return filas
                .GroupBy(f => new { f.CategoriaId, f.Nombre })
                .Select(g => new ReporteCategoriaDto
                {
                    CategoriaId = g.Key.CategoriaId,
                    NombreCategoria = g.Key.Nombre,
                    UnidadesVendidas = g.Sum(x => x.Cantidad),
                    Ingresos = g.Sum(x => x.TotalLinea)
                })
                .OrderByDescending(c => c.Ingresos)
                .ThenByDescending(c => c.UnidadesVendidas)
                .Take(8)
                .ToList();
        }

        private static Periodo PeriodoMes(int anio, int mes)
        {
            var inicio = new DateTime(anio, mes, 1, 0, 0, 0, DateTimeKind.Utc);
            var etiqueta = CulturaPe.TextInfo.ToTitleCase(inicio.ToString("MMMM yyyy", CulturaPe));
            return new Periodo(etiqueta, inicio, inicio.AddMonths(1));
        }

        private static Periodo PeriodoAnio(int anio)
        {
            var inicio = new DateTime(anio, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            return new Periodo($"Año {anio}", inicio, inicio.AddYears(1));
        }

        private readonly record struct Periodo(string Etiqueta, DateTime Desde, DateTime HastaExclusivo);
    }
}
