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
                var marketplace = await ArmarMarketplaceAsync(
                    actual.Desde, actual.HastaExclusivo, anterior.Desde, anterior.HastaExclusivo);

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
                    Atencion = atencion,
                    Marketplace = marketplace
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ReporteAdminServicio.EscritorioAsync");
                return ResultadoOperacion<ReporteEscritorioDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        /// <summary>
        /// Indicadores propios de la multitienda: lo que vende la plataforma (GMV),
        /// lo que gana (comisión + suscripciones), lo que invierte (cupones) y qué
        /// tiendas mueven las ventas.
        /// </summary>
        private async Task<ReporteEscritorioMarketplaceDto> ArmarMarketplaceAsync(
            DateTime desde, DateTime hasta, DateTime desdeAnt, DateTime hastaAnt)
        {
            IQueryable<Modelo.VentaXqm.Orden> Pagadas(DateTime d, DateTime h) =>
                _context.Ordenes.AsNoTracking()
                    .Where(o => o.Fecha >= d && o.Fecha < h && EstadosOrdenPagada.Contains(o.Estado));

            var act = await Pagadas(desde, hasta)
                .GroupBy(_ => 1)
                .Select(g => new { Total = g.Sum(o => o.Total), Pedidos = g.Count(), Cupones = g.Sum(o => o.DescuentoCupon) })
                .FirstOrDefaultAsync();
            var ant = await Pagadas(desdeAnt, hastaAnt)
                .GroupBy(_ => 1)
                .Select(g => new { Total = g.Sum(o => o.Total), Pedidos = g.Count() })
                .FirstOrDefaultAsync();

            IQueryable<Modelo.VentaXqm.Suborden> SubsVendidas(DateTime d, DateTime h) =>
                _context.Subordenes.AsNoTracking()
                    .Where(s => s.Estado != TipoEstadoSuborden.Cancelada
                        && s.Orden.Fecha >= d && s.Orden.Fecha < h
                        && EstadosOrdenPagada.Contains(s.Orden.Estado));

            var comision = await SubsVendidas(desde, hasta).SumAsync(s => (decimal?)s.MontoComision) ?? 0m;
            var comisionAnt = await SubsVendidas(desdeAnt, hastaAnt).SumAsync(s => (decimal?)s.MontoComision) ?? 0m;

            var top = await SubsVendidas(desde, hasta)
                .GroupBy(s => new { s.VendedorId, s.Vendedor.NombreTienda, s.Vendedor.SlugTienda })
                .Select(g => new ReporteEscritorioTiendaDto
                {
                    VendedorId = g.Key.VendedorId,
                    NombreTienda = g.Key.NombreTienda,
                    SlugTienda = g.Key.SlugTienda,
                    Pedidos = g.Count(),
                    Ventas = g.Sum(s => s.Subtotal),
                    Comision = g.Sum(s => s.MontoComision),
                })
                .OrderByDescending(t => t.Ventas)
                .Take(5)
                .ToListAsync();

            var tiendasConVentas = await SubsVendidas(desde, hasta).Select(s => s.VendedorId).Distinct().CountAsync();
            var tiendasActivas = await _context.Vendedores.AsNoTracking()
                .CountAsync(v => v.Estado == TipoEstadoVendedor.Activo);

            var suscripciones = await _context.Transacciones.AsNoTracking()
                .Where(t => t.Tipo == TipoTransaccion.PagoSuscripcion && t.Estado == TipoEstadoTransaccion.Completada
                    && t.Fecha >= desde && t.Fecha < hasta)
                .SumAsync(t => (decimal?)t.Monto) ?? 0m;

            var clientesNuevos = await _context.Usuarios.AsNoTracking()
                .CountAsync(u => u.FechaAlta >= desde && u.FechaAlta < hasta
                    && u.UsuarioRoles.Any(r => r.RolId == (short)TipoRol.Cliente));

            var pedidos = act?.Pedidos ?? 0;
            return new ReporteEscritorioMarketplaceDto
            {
                VentasBrutas = act?.Total ?? 0m,
                VentasBrutasAnterior = ant?.Total ?? 0m,
                Comision = comision,
                ComisionAnterior = comisionAnt,
                PedidosPagados = pedidos,
                PedidosPagadosAnterior = ant?.Pedidos ?? 0,
                TicketPromedio = pedidos > 0 ? Math.Round((act?.Total ?? 0m) / pedidos, 2) : 0m,
                IngresoSuscripciones = suscripciones,
                DescuentoCupones = act?.Cupones ?? 0m,
                TiendasConVentas = tiendasConVentas,
                TiendasActivas = tiendasActivas,
                ClientesNuevos = clientesNuevos,
                TopTiendas = top,
            };
        }

        private async Task<List<ReporteEscritorioAtencionDto>> ArmarAtencionAsync()
        {
            var ahoraUtc = DateTime.UtcNow;
            var reclamosPendientes = await _context.LibrosReclamacion.AsNoTracking()
                .CountAsync(r => r.Estado == "pendiente");
            var reclamosVencidos = await _context.LibrosReclamacion.AsNoTracking()
                .CountAsync(r => r.Estado == "pendiente" && r.FechaLimiteRespuesta < ahoraUtc);
            var disputas = await _context.Ordenes.AsNoTracking()
                .CountAsync(o => o.Estado == TipoEstadoOrden.Disputada);
            var reembolsos = await _context.Transacciones.AsNoTracking()
                .CountAsync(t => t.Tipo == TipoTransaccion.Reembolso && t.Estado == TipoEstadoTransaccion.Pendiente);
            var pendientePago = await _context.Ordenes.AsNoTracking()
                .CountAsync(o => o.Estado == TipoEstadoOrden.PendientePago);
            var porPreparar = await _context.Ordenes.AsNoTracking()
                .CountAsync(o => o.Estado == TipoEstadoOrden.Pagada);
            var porEnviar = await _context.Ordenes.AsNoTracking()
                .CountAsync(o => o.Subordenes.Any(s => s.Estado == TipoEstadoSuborden.EnPreparacion));
            var stockBajo = await _context.Stocks.AsNoTracking()
                .CountAsync(s => s.Variante.Activa
                    && s.Variante.Producto.Estado == TipoEstadoProducto.Activo
                    && s.CantidadDisponible <= s.UmbralStockBajo);
            var mensajes = await _context.MensajesContacto.AsNoTracking()
                .CountAsync(m => m.Estado == TipoEstadoContacto.Nuevo);
            var verificaciones = await _context.SolicitudesVerificacion.AsNoTracking()
                .CountAsync(s => s.Estado == TipoEstadoSolicitudVerificacion.Enviada);

            return
            [
                Item("reclamos", "Reclamos por responder",
                    reclamosVencidos > 0 ? $"{reclamosVencidos} fuera del plazo legal" : "Libro de Reclamaciones",
                    reclamosPendientes, reclamosVencidos > 0 ? "rosa" : "ambar"),
                Item("disputas", "Pedidos en disputa", "Reembolso o contracargo reportado", disputas, "rosa"),
                Item("reembolsos", "Reembolsos pendientes", "Por devolver a clientes", reembolsos, "violeta"),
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
