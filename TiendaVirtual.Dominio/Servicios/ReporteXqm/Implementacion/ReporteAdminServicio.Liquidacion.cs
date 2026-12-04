using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.ReporteXqm;

namespace TiendaVirtual.Dominio.Servicios.ReporteXqm.Implementacion
{
    public partial class ReporteAdminServicio
    {
        /// <summary>
        /// Liquidación por tienda del periodo: ventas de sus subórdenes pagadas,
        /// comisión retenida por la plataforma y neto a pagar (separando lo ya
        /// entregado —liquidable— de lo que sigue en curso).
        /// </summary>
        public async Task<ResultadoOperacion<ReporteLiquidacionTiendasDto>> LiquidacionTiendasAsync(int anio, int mes)
        {
            try
            {
                var p = ResolverPeriodoTabla(anio, mes);

                var filas = await _context.Subordenes.AsNoTracking()
                    .Where(s => s.Estado != TipoEstadoSuborden.Cancelada
                        && s.Orden.Fecha >= p.Desde && s.Orden.Fecha < p.HastaExclusivo
                        && EstadosOrdenPagada.Contains(s.Orden.Estado))
                    .GroupBy(s => new { s.VendedorId, s.Vendedor.NombreTienda })
                    .Select(g => new
                    {
                        g.Key.VendedorId,
                        g.Key.NombreTienda,
                        Pedidos = g.Count(),
                        Ventas = g.Sum(s => s.Subtotal),
                        Comision = g.Sum(s => s.MontoComision),
                        Neto = g.Sum(s => s.MontoVendedor),
                        Liquidable = g.Sum(s => s.Estado == TipoEstadoSuborden.Entregada ? s.MontoVendedor : 0m),
                        EnCurso = g.Sum(s => s.Estado == TipoEstadoSuborden.Pendiente || s.Estado == TipoEstadoSuborden.EnPreparacion || s.Estado == TipoEstadoSuborden.EnCamino
                            ? s.MontoVendedor : 0m),
                        Disputa = g.Count(s => s.Estado == TipoEstadoSuborden.EnDisputa),
                    })
                    .OrderByDescending(x => x.Ventas)
                    .ToListAsync();

                var ids = filas.Select(f => f.VendedorId).ToList();

                var unidades = await _context.ItemsOrden.AsNoTracking()
                    .Where(i => ids.Contains(i.Suborden.VendedorId)
                        && i.Suborden.Estado != TipoEstadoSuborden.Cancelada
                        && i.Suborden.Orden.Fecha >= p.Desde && i.Suborden.Orden.Fecha < p.HastaExclusivo
                        && EstadosOrdenPagada.Contains(i.Suborden.Orden.Estado))
                    .GroupBy(i => i.Suborden.VendedorId)
                    .Select(g => new { VendedorId = g.Key, Unidades = g.Sum(i => i.Cantidad) })
                    .ToDictionaryAsync(x => x.VendedorId, x => x.Unidades);

                var planes = await _context.Suscripciones.AsNoTracking()
                    .Where(s => ids.Contains(s.VendedorId)
                        && (s.Estado == TipoEstadoSuscripcion.Activa || s.Estado == TipoEstadoSuscripcion.EnPrueba))
                    .OrderByDescending(s => s.SuscripcionId)
                    .Select(s => new { s.VendedorId, s.Plan.Nombre })
                    .ToListAsync();

                var tiendas = filas.Select(f => new ReporteLiquidacionFilaDto
                {
                    VendedorId = f.VendedorId,
                    NombreTienda = f.NombreTienda,
                    Plan = planes.FirstOrDefault(x => x.VendedorId == f.VendedorId)?.Nombre,
                    Pedidos = f.Pedidos,
                    Unidades = unidades.TryGetValue(f.VendedorId, out var u) ? u : 0,
                    Ventas = f.Ventas,
                    Comision = f.Comision,
                    TasaPromedio = f.Ventas > 0 ? Math.Round(f.Comision * 100m / f.Ventas, 2) : 0m,
                    Neto = f.Neto,
                    NetoLiquidable = f.Liquidable,
                    NetoEnCurso = f.EnCurso,
                    EnDisputa = f.Disputa,
                }).ToList();

                return ResultadoOperacion<ReporteLiquidacionTiendasDto>.SetExito(new ReporteLiquidacionTiendasDto
                {
                    Periodo = p.ToDto(),
                    Kpis = new List<ReporteKpiDto>
                    {
                        Kpi("ventas", "Ventas de tiendas", tiendas.Sum(t => t.Ventas), "moneda", null),
                        Kpi("comision", "Comisión plataforma", tiendas.Sum(t => t.Comision), "moneda", null),
                        Kpi("neto", "Neto para tiendas", tiendas.Sum(t => t.Neto), "moneda", null),
                        Kpi("liquidable", "Liquidable (entregado)", tiendas.Sum(t => t.NetoLiquidable), "moneda", null),
                        Kpi("encurso", "En curso", tiendas.Sum(t => t.NetoEnCurso), "moneda", null),
                        Kpi("tiendas", "Tiendas con ventas", tiendas.Count, "entero", null),
                    },
                    Tiendas = tiendas,
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ReporteAdminServicio.LiquidacionTiendasAsync");
                return ResultadoOperacion<ReporteLiquidacionTiendasDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }
    }
}
