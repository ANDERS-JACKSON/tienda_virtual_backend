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
                var atencion = await AtencionAsync(vendedor.VendedorId);
                var cobros = await CobrosAsync(vendedor.VendedorId, actual);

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
                        VentasPorCategoria = categorias,
                        Atencion = atencion,
                        Cobros = cobros
                    });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ReporteVendedorServicio.EscritorioAsync");
                return ResultadoOperacion<ReporteVendedorEscritorioDto>.SetError(
                    "Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        /// <summary>Lo que la tienda debe atender hoy.</summary>
        private async Task<List<ReporteEscritorioAtencionDto>> AtencionAsync(int vendedorId)
        {
            var porPreparar = await PedidosPagados(vendedorId)
                .CountAsync(s => s.Estado == TipoEstadoSuborden.Pendiente || s.Estado == TipoEstadoSuborden.EnPreparacion);
            var enCamino = await _context.Subordenes.AsNoTracking()
                .CountAsync(s => s.VendedorId == vendedorId && s.Estado == TipoEstadoSuborden.EnCamino);
            var stockBajo = await _context.Stocks.AsNoTracking()
                .CountAsync(st => st.Variante.Producto.VendedorId == vendedorId
                    && st.Variante.Activa
                    && st.Variante.Producto.Estado == TipoEstadoProducto.Activo
                    && st.Variante.Producto.Tipo != TipoProducto.Patron
                    && st.CantidadDisponible <= st.UmbralStockBajo);
            var resenas = await _context.ResenasProducto.AsNoTracking()
                .CountAsync(r => r.Producto.VendedorId == vendedorId && r.RespuestaVendedor == null);
            var reclamos = await _context.LibrosReclamacion.AsNoTracking()
                .CountAsync(r => r.VendedorId == vendedorId && r.Estado == "pendiente");
            var pausadosAdmin = await _context.Productos.AsNoTracking()
                .CountAsync(p => p.VendedorId == vendedorId && p.MotivoPausaAdmin != null);

            static ReporteEscritorioAtencionDto Item(string clave, string etiqueta, string detalle, int total, string tono) =>
                new() { Clave = clave, Etiqueta = etiqueta, Detalle = detalle, Total = total, Tono = tono };

            return
            [
                Item("por_preparar", "Por preparar y enviar", "Pedidos pagados esperando despacho", porPreparar, porPreparar > 0 ? "ambar" : "gris"),
                Item("en_camino", "En camino", "Marca como entregados al confirmar", enCamino, "azul"),
                Item("stock_bajo", "Stock bajo", "Variantes por reponer", stockBajo, stockBajo > 0 ? "rosa" : "gris"),
                Item("resenas", "Reseñas sin responder", "Responder mejora tu reputación", resenas, "violeta"),
                Item("reclamos", "Reclamos abiertos", "Libro de Reclamaciones", reclamos, reclamos > 0 ? "rosa" : "gris"),
                Item("pausados", "Pausados por administración", "Revisa el motivo y corrige", pausadosAdmin, pausadosAdmin > 0 ? "rosa" : "gris"),
            ];
        }

        private async Task<ReporteVendedorCobrosDto> CobrosAsync(int vendedorId, Periodo p)
        {
            var subs = PedidosPagados(vendedorId);
            var liquidable = await subs.Where(s => s.Estado == TipoEstadoSuborden.Entregada).SumAsync(s => (decimal?)s.MontoVendedor) ?? 0m;
            var enCurso = await subs.Where(s => s.Estado == TipoEstadoSuborden.Pendiente || s.Estado == TipoEstadoSuborden.EnPreparacion || s.Estado == TipoEstadoSuborden.EnCamino)
                .SumAsync(s => (decimal?)s.MontoVendedor) ?? 0m;
            var periodo = await subs.Where(s => s.Orden.Fecha >= p.Desde && s.Orden.Fecha < p.HastaExclusivo)
                .GroupBy(_ => 1)
                .Select(g => new { Ventas = g.Sum(s => s.Subtotal), Comision = g.Sum(s => s.MontoComision), Neto = g.Sum(s => s.MontoVendedor) })
                .FirstOrDefaultAsync();
            var plan = await _context.Suscripciones.AsNoTracking()
                .Where(s => s.VendedorId == vendedorId
                    && (s.Estado == TipoEstadoSuscripcion.Activa || s.Estado == TipoEstadoSuscripcion.EnPrueba))
                .OrderByDescending(s => s.SuscripcionId)
                .Select(s => new { s.Plan.Nombre, s.Plan.TasaComision })
                .FirstOrDefaultAsync();
            return new ReporteVendedorCobrosDto
            {
                NetoLiquidable = liquidable,
                NetoEnCurso = enCurso,
                VentasPeriodo = periodo?.Ventas ?? 0m,
                ComisionPeriodo = periodo?.Comision ?? 0m,
                NetoPeriodo = periodo?.Neto ?? 0m,
                TasaComisionPlan = plan?.TasaComision,
                PlanNombre = plan?.Nombre,
            };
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
