using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Modelo.PagoXqm;
using TiendaVirtual.Dominio.Modelo.VentaXqm;
using TiendaVirtual.Dominio.Utilidad;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.Sistema;
using TiendaVirtual.Intercambio.Dto.VentaXqm;

namespace TiendaVirtual.Dominio.Servicios.VentaXqm.Implementacion
{
    public partial class OrdenServicio
    {
        public async Task<ResultadoOperacion<PaginacionRespuestaDto<OrdenAdminListadoDto>>> ListarAdminAsync(
            string? busqueda, TipoEstadoOrden? estado, DateTime? fechaDesde, DateTime? fechaHasta,
            int pagina, int tamanioPagina)
        {
            try
            {
                pagina = Math.Max(1, pagina);
                tamanioPagina = Math.Clamp(tamanioPagina, 1, 100);

                var query = _context.Ordenes.AsNoTracking().AsQueryable();

                if (!string.IsNullOrWhiteSpace(busqueda))
                {
                    var term = busqueda.Trim().ToLower();
                    query = query.Where(o =>
                        o.NumeroOrden.ToLower().Contains(term) ||
                        o.CorreoCliente.ToLower().Contains(term) ||
                        (o.TelefonoCliente != null && o.TelefonoCliente.Contains(term)) ||
                        (o.Cliente.Persona.Nombres + " " + (o.Cliente.Persona.ApellidoPaterno ?? "")).ToLower().Contains(term) ||
                        (o.Cliente.Persona.NumeroDocumento != null && o.Cliente.Persona.NumeroDocumento.Contains(term)) ||
                        o.Subordenes.Any(s => s.NumeroSuborden.ToLower().Contains(term)
                            || s.Vendedor.NombreTienda.ToLower().Contains(term)));
                }
                if (estado.HasValue) query = query.Where(o => o.Estado == estado.Value);
                if (fechaDesde.HasValue) query = query.Where(o => o.Fecha >= fechaDesde.Value);
                if (fechaHasta.HasValue)
                    query = query.Where(o => o.Fecha < fechaHasta.Value.Date.AddDays(1));

                var total = await query.CountAsync();
                // Más recientes primero (antes se ordenaba por el UUID: orden aleatorio).
                var filas = await query
                    .OrderByDescending(o => o.Fecha)
                    .ThenByDescending(o => o.NumeroOrden)
                    .Skip((pagina - 1) * tamanioPagina).Take(tamanioPagina)
                    .Select(o => new
                    {
                        o.OrdenId,
                        o.NumeroOrden,
                        o.CorreoCliente,
                        o.TelefonoCliente,
                        Nombres = o.Cliente.Persona.Nombres,
                        Apellido = o.Cliente.Persona.ApellidoPaterno,
                        o.Total,
                        o.Subtotal,
                        o.Estado,
                        o.Fecha,
                        o.ModalidadEntrega,
                        o.PuntoRecojoNombre,
                        o.CodigoCupon,
                        o.DescuentoCupon,
                        Tiendas = o.Subordenes.Select(s => s.Vendedor.NombreTienda).ToList(),
                        Unidades = o.Subordenes.SelectMany(s => s.Items).Sum(i => (int?)i.Cantidad) ?? 0,
                    })
                    .ToListAsync();

                var items = filas.Select(o => new OrdenAdminListadoDto
                {
                    OrdenId = o.OrdenId,
                    NumeroOrden = o.NumeroOrden,
                    CorreoCliente = o.CorreoCliente,
                    TelefonoCliente = o.TelefonoCliente,
                    NombreCliente = string.IsNullOrWhiteSpace(o.Nombres)
                        ? o.CorreoCliente
                        : $"{o.Nombres} {o.Apellido}".Trim(),
                    Total = o.Total,
                    Subtotal = o.Subtotal,
                    Estado = new EnumeracionDto((int)o.Estado, o.Estado.GetDescription()),
                    CantidadSubordenes = o.Tiendas.Count,
                    Tiendas = o.Tiendas.Distinct().ToList(),
                    CantidadItems = o.Unidades,
                    ModalidadEntrega = o.ModalidadEntrega,
                    PuntoRecojoNombre = o.PuntoRecojoNombre,
                    CodigoCupon = o.CodigoCupon,
                    DescuentoCupon = o.DescuentoCupon,
                    FechaCreacion = o.Fecha
                }).ToList();

                return ResultadoOperacion<PaginacionRespuestaDto<OrdenAdminListadoDto>>.SetExito(
                    new PaginacionRespuestaDto<OrdenAdminListadoDto>
                    {
                        Items = items, Pagina = pagina, TamanioPagina = tamanioPagina,
                        TotalRegistros = total, HayMas = pagina * tamanioPagina < total
                    });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en OrdenServicio.ListarAdminAsync");
                return ResultadoOperacion<PaginacionRespuestaDto<OrdenAdminListadoDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<OrdenAdminResumenDto>> ObtenerResumenAdminAsync()
        {
            try
            {
                var hoy = DateTime.UtcNow.Date;
                var inicioMes = new DateTime(hoy.Year, hoy.Month, 1, 0, 0, 0, DateTimeKind.Utc);

                var totalHoy = await _context.Ordenes.CountAsync(o => o.Fecha >= hoy);
                var totalMes = await _context.Ordenes.CountAsync(o => o.Fecha >= inicioMes);
                var pendientes = await _context.Ordenes
                    .CountAsync(o => o.Estado == TipoEstadoOrden.PendientePago);
                var porDespachar = await _context.Ordenes
                    .CountAsync(o => o.Subordenes.Any(s => s.Estado == TipoEstadoSuborden.Pendiente || s.Estado == TipoEstadoSuborden.EnPreparacion)
                        && (o.Estado == TipoEstadoOrden.Pagada || o.Estado == TipoEstadoOrden.EnPreparacion));
                var enCamino = await _context.Ordenes.CountAsync(o => o.Estado == TipoEstadoOrden.EnCamino);
                var disputas = await _context.Ordenes.CountAsync(o => o.Estado == TipoEstadoOrden.Disputada);
                var estadosVenta = new[] { TipoEstadoOrden.Pagada, TipoEstadoOrden.EnPreparacion, TipoEstadoOrden.EnCamino, TipoEstadoOrden.Entregada };
                var ventasMes = await _context.Ordenes
                    .Where(o => o.Fecha >= inicioMes && estadosVenta.Contains(o.Estado))
                    .SumAsync(o => (decimal?)o.Total) ?? 0m;

                return ResultadoOperacion<OrdenAdminResumenDto>.SetExito(new OrdenAdminResumenDto
                {
                    TotalOrdenesHoy = totalHoy,
                    TotalOrdenesMes = totalMes,
                    PendientesPago = pendientes,
                    PorDespachar = porDespachar,
                    EnCamino = enCamino,
                    EnDisputa = disputas,
                    VentasMes = ventasMes,
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en OrdenServicio.ObtenerResumenAdminAsync");
                return ResultadoOperacion<OrdenAdminResumenDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public Task<ResultadoOperacion<OrdenDto>> ObtenerAdminDetalleAsync(Guid ordenId)
            => ObtenerDetalleInternoAsync(ordenId, clienteId: null, vistaAdmin: true);

        public async Task<ResultadoOperacion<bool>> CancelarAdminAsync(Guid ordenId, CancelarOrdenAdminDto dto, Guid? adminId = null)
        {
            using var trx = await _context.Database.BeginTransactionAsync();
            try
            {
                if (dto == null || string.IsNullOrWhiteSpace(dto.Motivo) || dto.Motivo.Trim().Length < 10)
                    return ResultadoOperacion<bool>.SetError("El motivo debe tener al menos 10 caracteres.");
                var motivo = dto.Motivo.Trim();
                if (motivo.Length > 500) motivo = motivo[..500];

                var orden = await _context.Ordenes
                    .Include(o => o.Subordenes)
                        .ThenInclude(s => s.Items)
                            .ThenInclude(i => i.Variante!)
                                .ThenInclude(v => v.Stock)
                    .FirstOrDefaultAsync(o => o.OrdenId == ordenId);
                if (orden == null) return ResultadoOperacion<bool>.SetError("Orden no encontrada.");

                var algunaDespachada = orden.Subordenes.Any(s =>
                    s.Estado is TipoEstadoSuborden.EnCamino or TipoEstadoSuborden.Entregada);
                var cancelable = orden.Estado is TipoEstadoOrden.PendientePago or TipoEstadoOrden.Pagada
                    || (orden.Estado == TipoEstadoOrden.EnPreparacion && !algunaDespachada);
                if (!cancelable || algunaDespachada)
                    return ResultadoOperacion<bool>.SetError(
                        "Solo se pueden cancelar pedidos que ninguna tienda haya despachado todavía.");

                var eraPendiente = orden.Estado == TipoEstadoOrden.PendientePago;
                var eraPagada = !eraPendiente;

                // Stock: si estaba pendiente, se libera la reserva; si ya estaba pagado,
                // la reserva se liberó al pagar y solo vuelven las unidades a disponible.
                foreach (var item in orden.Subordenes.SelectMany(s => s.Items))
                {
                    if (item.TipoProducto == TipoProducto.Patron || item.Variante?.Stock == null) continue;
                    var stock = item.Variante.Stock;
                    if (eraPendiente)
                        stock.CantidadReservada = Math.Max(0, stock.CantidadReservada - item.Cantidad);
                    stock.CantidadDisponible += item.Cantidad;
                }

                // El uso del cupón vuelve a estar disponible.
                if (orden.CuponPedidoId is int cuponId)
                {
                    var cupon = await _context.CuponesPedido.FirstOrDefaultAsync(c => c.CuponPedidoId == cuponId);
                    if (cupon != null && cupon.UsosRealizados > 0)
                        cupon.UsosRealizados -= 1;
                }

                // Cobros en curso que ya no deben confirmarse.
                var enCurso = await _context.Transacciones
                    .Where(t => t.OrdenId == orden.OrdenId && t.Tipo == TipoTransaccion.PagoOrden &&
                                (t.Estado == TipoEstadoTransaccion.Pendiente || t.Estado == TipoEstadoTransaccion.Procesando))
                    .ToListAsync();
                foreach (var t in enCurso) t.Estado = TipoEstadoTransaccion.Cancelada;

                orden.Estado = TipoEstadoOrden.Cancelada;
                orden.MotivoCancelacion = motivo;
                foreach (var s in orden.Subordenes)
                    s.Estado = TipoEstadoSuborden.Cancelada;

                HistorialPedido.RegistrarOrden(
                    _context, orden, TipoEstadoOrden.Cancelada, "Pedido cancelado por la tienda",
                    motivo + (eraPagada ? " · Se registró el reembolso pendiente." : string.Empty),
                    ActoresHistorial.Admin, adminId);

                if (eraPagada)
                {
                    _context.Transacciones.Add(new Transaccion
                    {
                        TransaccionId = Guid.NewGuid(),
                        OrdenId = orden.OrdenId,
                        UsuarioId = orden.ClienteId,
                        Proveedor = "MANUAL",
                        Tipo = TipoTransaccion.Reembolso,
                        Monto = orden.Total,
                        Estado = TipoEstadoTransaccion.Pendiente,
                        MetodoPago = "Reembolso admin",
                        Fecha = DateTime.UtcNow
                    });
                }

                await _context.SaveChangesAsync();
                await trx.CommitAsync();

                await _notificacionServicio.CrearAsync(
                    orden.ClienteId,
                    TipoNotificacion.OrdenCanceladaAdmin,
                    "Tu pedido fue cancelado",
                    $"El administrador canceló tu pedido {orden.NumeroOrden}. Motivo: {motivo}",
                    new { ordenId = orden.OrdenId });

                // Cada tienda involucrada se entera para no preparar ni despachar.
                var vendedoresIds = orden.Subordenes.Select(s => s.VendedorId).Distinct().ToList();
                var vendedores = await _context.Vendedores.AsNoTracking()
                    .Where(v => vendedoresIds.Contains(v.VendedorId))
                    .Select(v => new { v.VendedorId, v.UsuarioId })
                    .ToListAsync();
                foreach (var sub in orden.Subordenes)
                {
                    var usuarioVendedor = vendedores.FirstOrDefault(v => v.VendedorId == sub.VendedorId)?.UsuarioId;
                    if (usuarioVendedor == null) continue;
                    await _notificacionServicio.CrearAsync(
                        usuarioVendedor.Value,
                        TipoNotificacion.OrdenCanceladaAdmin,
                        "Pedido cancelado",
                        $"El pedido {sub.NumeroSuborden} fue cancelado por administración. No lo prepares ni lo envíes. Motivo: {motivo}",
                        new { subordenId = sub.SubordenId });
                }

                _correoPedido?.Encolar(orden.OrdenId, PlantillaCorreo.PedidoCanceladoCliente, motivo);
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                await trx.RollbackAsync();
                _logger.LogError(ex, "Error en OrdenServicio.CancelarAdminAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }
    }
}
