using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Utilidad;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.ReporteXqm;
using TiendaVirtual.Intercambio.Dto.Sistema;
using TiendaVirtual.Intercambio.Dto.VentaXqm;

namespace TiendaVirtual.Dominio.Servicios.ReporteXqm.Implementacion
{
    public partial class ReporteAdminServicio
    {
        public async Task<ResultadoOperacion<ReporteEscritorioDto>> EscritorioAsync(string? filtro = "mes")
        {
            try
            {
                var porAnio = string.Equals(filtro, "anio", StringComparison.OrdinalIgnoreCase);
                var ahora = DateTime.UtcNow;
                var actual = porAnio
                    ? ResolverPeriodoTabla(ahora.Year, 0)
                    : ResolverPeriodoTabla(ahora.Year, ahora.Month);
                var anterior = porAnio
                    ? ResolverPeriodoTabla(ahora.Year - 1, 0)
                    : ResolverPeriodoTabla(actual.DesdeAnterior.Year, actual.DesdeAnterior.Month);

                var serieActual = porAnio
                    ? await SerieMensualVentasAsync(actual)
                    : await SerieDiariaVentasAsync(actual);
                var serieAnterior = porAnio
                    ? await SerieMensualVentasAsync(anterior)
                    : await SerieDiariaVentasAsync(anterior);

                var puntos = new List<ReporteEscritorioPuntoDto>(serieActual.Count);
                for (var i = 0; i < serieActual.Count; i++)
                {
                    var etiqueta = porAnio
                        ? serieActual[i].Etiqueta
                        : serieActual[i].Fecha.Day.ToString("00");
                    puntos.Add(new ReporteEscritorioPuntoDto
                    {
                        Etiqueta = etiqueta,
                        Actual = serieActual[i].Monto,
                        Anterior = i < serieAnterior.Count ? serieAnterior[i].Monto : 0
                    });
                }

                var porEstado = await _context.Ordenes.AsNoTracking()
                    .Where(o => o.Fecha >= actual.Desde && o.Fecha < actual.HastaExclusivo)
                    .GroupBy(o => o.Estado)
                    .Select(g => new { Estado = g.Key, Cantidad = g.Count(), Monto = g.Sum(o => o.Total) })
                    .ToListAsync();

                var ultimas = await _context.Ordenes.AsNoTracking()
                    .OrderByDescending(o => o.Fecha)
                    .Take(8)
                    .Select(o => new
                    {
                        o.OrdenId,
                        o.NumeroOrden,
                        o.CorreoCliente,
                        o.Total,
                        o.Estado,
                        o.Fecha,
                        Nombre = (o.Cliente.Persona.Nombres + " " + o.Cliente.Persona.ApellidoPaterno).Trim()
                    })
                    .ToListAsync();

                var atencion = await ArmarAtencionAsync();

                return ResultadoOperacion<ReporteEscritorioDto>.SetExito(new ReporteEscritorioDto
                {
                    PeriodoEtiqueta = actual.Etiqueta,
                    Ventas = new ReporteEscritorioVentasDto
                    {
                        EtiquetaActual = actual.Etiqueta,
                        EtiquetaAnterior = "Periodo anterior",
                        Comparacion = "Comparado con " + anterior.Etiqueta.ToLowerInvariant(),
                        Puntos = puntos
                    },
                    PedidosPorEstado = porEstado
                        .OrderBy(d => (int)d.Estado)
                        .Select(d => new ReporteEstadoDto
                        {
                            Estado = new EnumeracionDto((int)d.Estado, d.Estado.GetDescription()),
                            Cantidad = d.Cantidad,
                            MontoTotal = d.Monto
                        })
                        .ToList(),
                    UltimosPedidos = ultimas.Select(o => new OrdenAdminListadoDto
                    {
                        OrdenId = o.OrdenId,
                        NumeroOrden = o.NumeroOrden,
                        CorreoCliente = o.CorreoCliente,
                        NombreCliente = string.IsNullOrWhiteSpace(o.Nombre) ? o.CorreoCliente : o.Nombre,
                        Total = o.Total,
                        Estado = new EnumeracionDto((int)o.Estado, o.Estado.GetDescription()),
                        FechaCreacion = o.Fecha
                    }).ToList(),
                    Atencion = atencion
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ReporteAdminServicio.EscritorioAsync");
                return ResultadoOperacion<ReporteEscritorioDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        private async Task<List<ReporteEscritorioAtencionDto>> ArmarAtencionAsync()
        {
            var pendientePago = await _context.Ordenes.AsNoTracking()
                .CountAsync(o => o.Estado == TipoEstadoOrden.PendientePago);
            var porPreparar = await _context.Ordenes.AsNoTracking()
                .CountAsync(o => o.Estado == TipoEstadoOrden.Pagada);
            var porEnviar = await _context.Ordenes.AsNoTracking()
                .CountAsync(o => o.Estado == TipoEstadoOrden.EnPreparacion);
            var stockBajo = await _context.Stocks.AsNoTracking()
                .CountAsync(s => s.Variante.Activa
                    && s.Variante.Producto.Estado == TipoEstadoProducto.Activo
                    && (s.CantidadDisponible - s.CantidadReservada) <= s.UmbralStockBajo);
            var mensajes = await _context.MensajesContacto.AsNoTracking()
                .CountAsync(m => m.Estado == TipoEstadoContacto.Nuevo);
            var verificaciones = await _context.SolicitudesVerificacion.AsNoTracking()
                .CountAsync(s => s.Estado == TipoEstadoSolicitudVerificacion.Enviada);

            return
            [
                Item("verificaciones", "Verificaciones", "Tiendas por revisar", verificaciones, "ambar"),
                Item("pendiente_pago", "Pendiente de pago", "Pedidos sin confirmar", pendientePago, "ambar"),
                Item("por_preparar", "Por preparar", "Pagados, falta alistarlos", porPreparar, "azul"),
                Item("por_enviar", "Por enviar", "En preparación, falta despacharlos", porEnviar, "violeta"),
                Item("stock_bajo", "Stock bajo", "Variantes por reponer", stockBajo, "rosa"),
                Item("mensajes", "Mensajes sin leer", "Formulario de contacto", mensajes, "gris"),
            ];

            static ReporteEscritorioAtencionDto Item(
                string clave, string etiqueta, string detalle, int total, string tono) => new()
            {
                Clave = clave,
                Etiqueta = etiqueta,
                Detalle = detalle,
                Total = total,
                Tono = tono
            };
        }
    }
}
