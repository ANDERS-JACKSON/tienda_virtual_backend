using System;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Extensiones.VentaXqm;
using TiendaVirtual.Dominio.Modelo.SeguridadXqm;
using TiendaVirtual.Dominio.Modelo.VentaXqm;
using TiendaVirtual.Dominio.Servicios.SoporteXqm;
using TiendaVirtual.Dominio.Utilidad;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.Sistema;
using TiendaVirtual.Intercambio.Dto.VentaXqm;

namespace TiendaVirtual.Dominio.Servicios.VentaXqm.Implementacion
{
    /// <summary>
    /// Toma el carrito del usuario y lo materializa en una orden + N subórdenes
    /// (una por vendedor), reservando stock y dejando la orden en PendientePago.
    /// El pago real se hace en otro flujo (pasarela externa).
    /// </summary>
    public partial class OrdenServicio : IOrdenServicio
    {
        // Respaldo si no hay plan vigente ni comisión por defecto configurada.
        private const decimal COMISION_RESPALDO = 10m;

        protected readonly TiendaVirtualDbContext _context;
        private readonly ILogger<OrdenServicio> _logger;
        private readonly INotificacionServicio _notificacionServicio;
        private readonly INotificadorCorreoPedido? _correoPedido;

        public OrdenServicio(TiendaVirtualDbContext context, INotificacionServicio notificacionServicio, ILogger<OrdenServicio> logger, INotificadorCorreoPedido? correoPedido = null)
        {
            _logger = logger;
            _context = context;
            _notificacionServicio = notificacionServicio;
            _correoPedido = correoPedido;
        }

        public Task<ResultadoOperacion<OrdenDto>> CrearAsync(Guid usuarioId, CrearOrdenDto dto)
            => CrearInternoAsync(usuarioId, dto, diferirFinalizacionCarrito: false);

        public Task<ResultadoOperacion<OrdenDto>> CrearReservandoParaCobroAsync(Guid usuarioId, CrearOrdenDto dto)
            => CrearInternoAsync(usuarioId, dto, diferirFinalizacionCarrito: true);

        private async Task<ResultadoOperacion<OrdenDto>> CrearInternoAsync(
            Guid usuarioId, CrearOrdenDto dto, bool diferirFinalizacionCarrito)
        {
            using var trx = await _context.Database.BeginTransactionAsync();
            try
            {
                // 1. Datos del cliente (correo/teléfono) para snapshot
                var cliente = await _context.Usuarios
                    .Where(u => u.UsuarioId == usuarioId)
                    .Select(u => new
                    {
                        u.UsuarioId,
                        u.Correo,
                        u.PersonaId,
                        TelefonoPersona = u.Persona.Telefono,
                        Documento = u.Persona.NumeroDocumento,
                        NombreCliente = (u.Persona.Nombres + " " + (u.Persona.ApellidoPaterno ?? "") + " " + (u.Persona.ApellidoMaterno ?? "")).Trim()
                    })
                    .FirstOrDefaultAsync();

                if (cliente == null)
                    return ResultadoOperacion<OrdenDto>.SetError("Usuario no encontrado.");

                // 2. Cargar carrito primero: si todo es patrón, no se pide dirección ni Shalom.
                var carrito = await _context.Carritos
                    .FirstOrDefaultAsync(c => c.UsuarioId == usuarioId);
                if (carrito == null)
                    return ResultadoOperacion<OrdenDto>.SetError("Tu carrito está vacío.");

                var items = await _context.ItemsCarrito
                    .Include(i => i.Variante).ThenInclude(v => v.Stock)
                    .Include(i => i.Variante).ThenInclude(v => v.Producto).ThenInclude(p => p.Vendedor)
                    .Include(i => i.Variante).ThenInclude(v => v.Producto).ThenInclude(p => p.Imagenes)
                    .Where(i => i.CarritoId == carrito.CarritoId)
                    .ToListAsync();

                if (items.Count == 0)
                    return ResultadoOperacion<OrdenDto>.SetError("Tu carrito está vacío.");

                var hayFisicos = items.Any(i => i.Variante.Producto.Tipo != TipoProducto.Patron);
                var modalidad = (dto.ModalidadEntrega ?? "domicilio").Trim().ToLowerInvariant();
                if (modalidad != "domicilio" && modalidad != "recojo")
                    return ResultadoOperacion<OrdenDto>.SetError("Elige envío a domicilio o retiro en punto.");
                if (!hayFisicos) modalidad = "domicilio";

                // 3. Domicilio pide dirección. Recojo pide un punto activo.
                Direccion? direccion = null;
                PuntoRecojo? punto = null;
                if (hayFisicos && modalidad == "recojo")
                {
                    if (dto.PuntoRecojoId is not int puntoId || puntoId <= 0)
                        return ResultadoOperacion<OrdenDto>.SetError("Selecciona un punto de recojo.");

                    punto = await _context.PuntosRecojo.FirstOrDefaultAsync(p =>
                        p.PuntoRecojoId == puntoId && p.Activo);
                    if (punto == null)
                        return ResultadoOperacion<OrdenDto>.SetError("Ese punto de recojo ya no está disponible.");
                }
                else if (hayFisicos)
                {
                    if (dto.DireccionId == null || dto.DireccionId == Guid.Empty)
                        return ResultadoOperacion<OrdenDto>.SetError(
                            "Indica una dirección de envío para los productos físicos.");

                    direccion = await _context.Direcciones.FirstOrDefaultAsync(d =>
                        d.DireccionId == dto.DireccionId && d.PersonaId == cliente.PersonaId);
                    if (direccion == null)
                        return ResultadoOperacion<OrdenDto>.SetError("La dirección no existe o no te pertenece.");
                    if (string.IsNullOrWhiteSpace(direccion.Referencia))
                        return ResultadoOperacion<OrdenDto>.SetError("Ingresa una referencia para ubicar la entrega.");
                }

                // Celular de contacto: obligatorio en todo pedido (la tienda coordina la entrega).
                // Prioridad: el del checkout → el del perfil → el de la dirección elegida.
                var telefonoContacto = NormalizarCelular(dto.TelefonoContacto);
                if (!string.IsNullOrWhiteSpace(dto.TelefonoContacto) && telefonoContacto == null)
                    return ResultadoOperacion<OrdenDto>.SetError(
                        "Ingresa un celular válido: 9 dígitos que empiecen con 9.");
                var telefonoPedido = telefonoContacto
                    ?? NormalizarCelular(cliente.TelefonoPersona)
                    ?? NormalizarCelular(direccion?.Telefono);
                if (telefonoPedido == null)
                    return ResultadoOperacion<OrdenDto>.SetError(
                        "Agrega tu número de celular para que la tienda pueda coordinar la entrega.");

                // Se guarda en el perfil para los próximos pedidos (y para el vendedor).
                if (telefonoContacto != null && NormalizarCelular(cliente.TelefonoPersona) != telefonoContacto)
                {
                    var personaCliente = await _context.Personas
                        .FirstOrDefaultAsync(p => p.PersonaId == cliente.PersonaId);
                    if (personaCliente != null) personaCliente.Telefono = telefonoContacto;
                }

                // 4. Método de envío solo para domicilio. El recojo no usa agencia.
                var vendedoresFisicos = items
                    .Where(i => i.Variante.Producto.Tipo != TipoProducto.Patron)
                    .Select(i => i.Variante.Producto.VendedorId)
                    .Distinct()
                    .ToList();
                var metodosPorVendedor = dto.MetodosEnvio?
                    .GroupBy(m => m.VendedorId)
                    .ToDictionary(g => g.Key, g => g.First().MetodoEnvioId)
                    ?? new Dictionary<int, int>();

                int? metodoDefectoId = null;
                if (vendedoresFisicos.Count > 0 && modalidad == "recojo")
                {
                    metodoDefectoId = null;
                }
                else if (vendedoresFisicos.Count > 0)
                {
                    if (dto.MetodoEnvioId is int elegido && elegido > 0)
                    {
                        var metodoElegido = await _context.MetodosEnvio
                            .FirstOrDefaultAsync(m => m.MetodoEnvioId == elegido && m.Activo);
                        if (metodoElegido == null
                            || metodoElegido.Codigo.Contains("RECOJO", StringComparison.OrdinalIgnoreCase))
                            return ResultadoOperacion<OrdenDto>.SetError("El método de envío no es válido.");
                        metodoDefectoId = metodoElegido.MetodoEnvioId;
                    }

                    metodoDefectoId ??= await _context.MetodosEnvio
                        .Where(m => m.Activo && m.Codigo == "SHALOM")
                        .Select(m => (int?)m.MetodoEnvioId)
                        .FirstOrDefaultAsync();

                    if (metodoDefectoId == null)
                    {
                        metodoDefectoId = await _context.MetodosEnvio
                            .Where(m => m.Activo)
                            .OrderBy(m => m.Orden)
                            .Select(m => (int?)m.MetodoEnvioId)
                            .FirstOrDefaultAsync();
                    }

                    if (metodoDefectoId == null)
                        return ResultadoOperacion<OrdenDto>.SetError(
                            "No hay métodos de envío configurados en el sistema.");

                    foreach (var vId in vendedoresFisicos)
                    {
                        if (!metodosPorVendedor.ContainsKey(vId))
                            metodosPorVendedor[vId] = metodoDefectoId.Value;
                    }

                    var idsMetodos = metodosPorVendedor.Values.Distinct().ToList();
                    var metodosEnvio = await _context.MetodosEnvio
                        .Where(m => idsMetodos.Contains(m.MetodoEnvioId) && m.Activo)
                        .ToListAsync();
                    if (metodosEnvio.Count != idsMetodos.Count)
                        return ResultadoOperacion<OrdenDto>.SetError("Algún método de envío no es válido.");
                }

                // 5. Validar productos / vendedores / plan / stock
                var now = DateTime.UtcNow;
                var vendedorIdsOrden = items.Select(i => i.Variante.Producto.VendedorId).Distinct().ToList();
                var suscripcionesVigentes = await _context.Suscripciones.AsNoTracking()
                    .Where(s => vendedorIdsOrden.Contains(s.VendedorId) &&
                                ((s.Estado == TipoEstadoSuscripcion.EnPrueba &&
                                  s.PruebaTerminaEn.HasValue &&
                                  s.PruebaTerminaEn > now) ||
                                 (s.Estado == TipoEstadoSuscripcion.Activa &&
                                  (!s.PeriodoFin.HasValue || s.PeriodoFin > now))))
                    .Select(s => new { s.VendedorId, s.SuscripcionId, s.Plan.TasaComision })
                    .ToListAsync();
                var tiendasConPlan = suscripcionesVigentes.Select(s => s.VendedorId).Distinct().ToList();

                // Comisión de la plataforma: la del plan vigente de cada tienda
                // (si tuviera dos, la más reciente); si no, la por defecto del sistema.
                var comisionPorDefecto = await _context.Configuracion.AsNoTracking()
                    .Select(c => (decimal?)c.ComisionPorDefecto)
                    .FirstOrDefaultAsync() ?? COMISION_RESPALDO;
                var tasaPorVendedor = suscripcionesVigentes
                    .GroupBy(s => s.VendedorId)
                    .ToDictionary(
                        g => g.Key,
                        g => Math.Clamp(g.OrderByDescending(s => s.SuscripcionId).First().TasaComision, 0m, 100m));

                foreach (var i in items)
                {
                    var p = i.Variante.Producto;
                    if (p.Estado != TipoEstadoProducto.Activo ||
                        !string.IsNullOrEmpty(p.MotivoPausaAdmin) ||
                        !i.Variante.Activa)
                        return ResultadoOperacion<OrdenDto>.SetError(
                            $"El producto '{p.Nombre}' ya no está disponible.");

                    if (p.Vendedor.Estado != TipoEstadoVendedor.Activo)
                        return ResultadoOperacion<OrdenDto>.SetError(
                            $"La tienda '{p.Vendedor.NombreTienda}' ya no está activa.");

                    // Una tienda no puede comprarse a sí misma (inflaría ventas y reseñas).
                    if (p.Vendedor.UsuarioId == usuarioId)
                        return ResultadoOperacion<OrdenDto>.SetError(
                            $"'{p.Nombre}' es de tu propia tienda; quítalo del carrito para continuar.");

                    if (!tiendasConPlan.Contains(p.VendedorId))
                        return ResultadoOperacion<OrdenDto>.SetError(
                            $"La tienda '{p.Vendedor.NombreTienda}' no está disponible en este momento.");

                    if (p.Tipo != TipoProducto.Patron)
                    {
                        var disponible = i.Variante.Stock?.CantidadDisponible ?? 0;
                        if (disponible < i.Cantidad)
                            return ResultadoOperacion<OrdenDto>.SetError(
                                $"No hay stock suficiente para '{p.Nombre}'. Reduce la cantidad e intenta de nuevo.");
                    }
                }

                // 6. Ofertas vigentes (1 query para todos los productos)
                var productosIds = items.Select(i => i.Variante.ProductoId).Distinct().ToList();
                var ofertas = await _context.Ofertas
                    .Include(o => o.VariantesEnlazadas)
                    .Where(o => productosIds.Contains(o.ProductoId)
                                && o.Activa
                                && o.FechaInicio <= now
                                && o.FechaFin >= now)
                    .ToListAsync();

                // Conteo de variantes activas por producto: sirve para decidir si la
                // oferta puede usar `PrecioOferta` (precio fijo) como fallback cuando
                // no hay porcentaje. Solo aplica si el producto tiene UNA variante
                // real; con múltiples variantes la única forma consistente es aplicar
                // el porcentaje al precio de cada variante.
                var conteoVariantesActivas = await _context.VariantesProducto.AsNoTracking()
                    .Where(v => productosIds.Contains(v.ProductoId) && v.Activa)
                    .GroupBy(v => v.ProductoId)
                    .Select(g => new { ProductoId = g.Key, Total = g.Count() })
                    .ToDictionaryAsync(x => x.ProductoId, x => x.Total);

                // 7. Crear orden (cabecera). Snapshot de la entrega.
                string direccionJson;
                string? notaRecojo = string.IsNullOrWhiteSpace(dto.HorarioRecojoNota)
                    ? null
                    : dto.HorarioRecojoNota.Trim();
                if (notaRecojo?.Length > 200) notaRecojo = notaRecojo[..200];

                if (hayFisicos && modalidad == "recojo" && punto != null)
                {
                    direccionJson = JsonSerializer.Serialize(new
                    {
                        ModalidadEntrega = "recojo",
                        NombreReceptor = (cliente.NombreCliente ?? "Cliente").Trim(),
                        DniReceptor = cliente.Documento,
                        Telefono = telefonoPedido,
                        Departamento = punto.Departamento ?? "",
                        Provincia = punto.Provincia ?? "",
                        Distrito = punto.Distrito ?? "",
                        Direccion = punto.Direccion,
                        Referencia = punto.Referencia,
                        PuntoRecojoNombre = punto.Nombre,
                        HorarioRecojo = punto.Horario,
                        HorarioNota = notaRecojo
                    });
                }
                else if (hayFisicos)
                {
                    var retiro = ResolverRetiro(dto, cliente.NombreCliente, cliente.Documento, telefonoPedido);
                    if (retiro.Error != null)
                        return ResultadoOperacion<OrdenDto>.SetError(retiro.Error);

                    direccionJson = JsonSerializer.Serialize(new
                    {
                        ModalidadEntrega = "domicilio",
                        direccion!.Etiqueta,
                        NombreReceptor = retiro.Nombre,
                        DniReceptor = retiro.Documento,
                        Telefono = retiro.Telefono,
                        direccion.Departamento,
                        direccion.Provincia,
                        direccion.Distrito,
                        Direccion = direccion.DireccionLinea,
                        direccion.Referencia
                    });
                }
                else
                {
                    direccionJson = "{}";
                }

                var numeroOrden = GenerarNumero("ORD");

                var orden = new Orden
                {
                    OrdenId = Guid.NewGuid(),
                    NumeroOrden = numeroOrden,
                    ClienteId = usuarioId,
                    CorreoCliente = cliente.Correo,
                    TelefonoCliente = telefonoPedido,
                    DireccionEnvio = direccionJson,
                    ModalidadEntrega = hayFisicos ? modalidad : "domicilio",
                    PuntoRecojoId = punto?.PuntoRecojoId,
                    PuntoRecojoNombre = punto?.Nombre,
                    PuntoRecojoDireccion = punto == null
                        ? null
                        : string.Join(", ", new[] { punto.Direccion, punto.Distrito, punto.Provincia, punto.Departamento }
                            .Where(s => !string.IsNullOrWhiteSpace(s))),
                    PuntoRecojoHorario = punto?.Horario,
                    HorarioRecojoNota = notaRecojo,
                    Notas = string.IsNullOrWhiteSpace(dto.Notas) ? null : dto.Notas.Trim(),
                    Estado = TipoEstadoOrden.PendientePago,
                    Fecha = DateTime.UtcNow,
                    Subtotal = 0,
                    TotalEnvio = 0,
                    TotalDescuento = 0,
                    DescuentoCupon = 0,
                    Total = 0
                };
                _context.Ordenes.Add(orden);
                await _context.SaveChangesAsync();

                // 8. Crear una suborden por cada vendedor, con sus items.
                //    El envío no suma al total: se paga aparte al momento del retiro.
                decimal subtotalOrden = 0;
                decimal descuentoOrden = 0;
                var subordenesCreadas = new List<(Guid SubordenId, string NumeroSuborden, int VendedorId, decimal Subtotal)>();

                foreach (var grupo in items.GroupBy(i => i.Variante.Producto.VendedorId))
                {
                    var soloDigitalGrupo = grupo.All(i => i.Variante.Producto.Tipo == TipoProducto.Patron);
                    int? metodoId = soloDigitalGrupo || modalidad == "recojo"
                        ? null
                        : metodosPorVendedor[grupo.Key];

                    // El envío lo paga el comprador en agencia (Shalom). No aplica a PDF.
                    var suborden = new Suborden
                    {
                        SubordenId = Guid.NewGuid(),
                        NumeroSuborden = GenerarNumero("SUB"),
                        OrdenId = orden.OrdenId,
                        VendedorId = grupo.Key,
                        MetodoEnvioId = metodoId,
                        MontoEnvio = 0m,
                        Estado = TipoEstadoSuborden.Pendiente,
                        Subtotal = 0,
                        MontoComision = 0,
                        MontoVendedor = 0
                    };
                    _context.Subordenes.Add(suborden);
                    await _context.SaveChangesAsync();

                    decimal subtotalSuborden = 0;
                    foreach (var i in grupo)
                    {
                        var p = i.Variante.Producto;
                        var oferta = PrecioOfertaUtil.Elegir(
                            ofertas.Where(o => o.ProductoId == p.ProductoId),
                            i.Variante.VarianteId,
                            now);

                        // El precio del item se calcula SIEMPRE con la misma fórmula
                        // que usan el carrito y el catálogo (PrecioOfertaUtil): así
                        // el precio que el comprador vio al agregar al carrito es el
                        // que se guarda en la orden. Con varias variantes se aplica
                        // el porcentaje al precio de la variante; sin variantes reales
                        // (una sola activa) se permite usar el `PrecioOferta` fijo
                        // como fallback.
                        var totalActivas = conteoVariantesActivas.TryGetValue(p.ProductoId, out var c) ? c : 0;
                        var soloUnaVariante = totalActivas <= 1;
                        var precioCalc = PrecioOfertaUtil.Calcular(
                            i.Variante.Precio, oferta, soloUnaVariante);

                        var precioFinal = precioCalc.PrecioActual;
                        var totalLinea = Math.Round(precioFinal * i.Cantidad, 2);
                        subtotalSuborden += totalLinea;

                        // Descuento por línea (para totalizar en la orden).
                        if (precioCalc.TieneDescuento && precioCalc.PrecioOriginal.HasValue)
                        {
                            descuentoOrden += Math.Round(
                                (precioCalc.PrecioOriginal.Value - precioFinal) * i.Cantidad, 2);
                        }

                        var imagen = p.Imagenes.FirstOrDefault(im => im.EsPrincipal)?.Url
                                     ?? p.Imagenes.OrderBy(im => im.Orden).FirstOrDefault()?.Url;

                        _context.ItemsOrden.Add(new ItemOrden
                        {
                            ItemOrdenId = Guid.NewGuid(),
                            SubordenId = suborden.SubordenId,
                            VarianteId = i.VarianteId,
                            NombreProducto = p.Nombre,
                            NombreVariante = i.Variante.Nombre,
                            PrecioUnitario = precioFinal,
                            // Se guarda solo si hubo descuento efectivo, para poder
                            // pintar el precio tachado en el histórico sin depender
                            // de la oferta actual (que puede vencer o cambiar).
                            PrecioOriginal = precioCalc.TieneDescuento
                                ? precioCalc.PrecioOriginal
                                : null,
                            Cantidad = i.Cantidad,
                            TotalLinea = totalLinea,
                            ImagenUrl = imagen,
                            TipoProducto = p.Tipo,
                            ArchivoPatronUrl = p.Tipo == TipoProducto.Patron ? p.ArchivoPatronUrl : null
                        });

                        // Reservar stock (sólo físicos)
                        if (p.Tipo != TipoProducto.Patron && i.Variante.Stock != null)
                        {
                            i.Variante.Stock.CantidadDisponible -= i.Cantidad;
                            i.Variante.Stock.CantidadReservada += i.Cantidad;
                        }
                    }

                    var tasa = tasaPorVendedor.TryGetValue(grupo.Key, out var t) ? t : comisionPorDefecto;
                    var comision = Math.Round(subtotalSuborden * tasa / 100m, 2);
                    suborden.Subtotal = subtotalSuborden;
                    suborden.TasaComision = tasa;
                    suborden.MontoComision = comision;
                    suborden.MontoVendedor = subtotalSuborden - comision;

                    subordenesCreadas.Add((suborden.SubordenId, suborden.NumeroSuborden, suborden.VendedorId, suborden.Subtotal));

                    subtotalOrden += subtotalSuborden;
                }

                // 9. Totales de la orden (envío no forma parte del cobro).
                //    `Subtotal` = suma de líneas (con ofertas). `DescuentoCupon` baja
                //    el total a pagar. `TotalDescuento` = ahorro por ofertas + cupón.
                decimal descuentoCupon = 0m;
                if (carrito.CuponPedidoId is int cuponPedidoId)
                {
                    var cupon = await _context.CuponesPedido
                        .FirstOrDefaultAsync(c => c.CuponPedidoId == cuponPedidoId);

                    if (cupon != null)
                    {
                        var ahora = DateTime.UtcNow;
                        var errorDisp = CuponPedidoUtil.ValidarDisponibilidad(cupon, ahora);
                        var errorMin = CuponPedidoUtil.ValidarMontoMinimo(cupon, subtotalOrden);
                        var usosCliente = await _context.Ordenes.AsNoTracking().CountAsync(o =>
                            o.CuponPedidoId == cupon.CuponPedidoId
                            && o.ClienteId == usuarioId
                            && o.Estado != TipoEstadoOrden.Cancelada
                            && o.OrdenId != orden.OrdenId);
                        var errorUsuario = CuponPedidoUtil.ValidarLimitePorUsuario(cupon, usosCliente);

                        // El cliente vio el total con el cupón: si ya no aplica, NO se
                        // cobra un monto mayor en silencio. Se aborta y se le avisa.
                        var errorCupon = errorDisp ?? errorMin ?? errorUsuario;
                        if (errorCupon != null)
                        {
                            await trx.RollbackAsync();
                            return ResultadoOperacion<OrdenDto>.SetError(
                                $"El cupón {cupon.Codigo} ya no se puede aplicar: {errorCupon} Quítalo del carrito para continuar.");
                        }

                        descuentoCupon = CuponPedidoUtil.CalcularDescuento(cupon, subtotalOrden);
                        orden.CuponPedidoId = cupon.CuponPedidoId;
                        orden.CodigoCupon = cupon.Codigo;
                        orden.DescuentoCupon = descuentoCupon;
                        cupon.UsosRealizados += 1;
                    }
                }

                orden.Subtotal = subtotalOrden;
                orden.TotalEnvio = 0m;
                orden.DescuentoCupon = descuentoCupon;
                orden.TotalDescuento = Math.Round(descuentoOrden + descuentoCupon, 2);
                orden.Total = Math.Round(Math.Max(0m, subtotalOrden - descuentoCupon), 2);
                if (orden.Total <= 0m)
                {
                    // La pasarela no procesa cobros de S/ 0: se avisa en vez de fallar al pagar.
                    await trx.RollbackAsync();
                    return ResultadoOperacion<OrdenDto>.SetError(
                        "El total a pagar no puede ser S/ 0.00. Revisa el cupón aplicado.");
                }

                HistorialPedido.RegistrarOrden(
                    _context, orden, TipoEstadoOrden.PendientePago, "Pedido creado",
                    $"{subordenesCreadas.Count} {(subordenesCreadas.Count == 1 ? "tienda" : "tiendas")} · Total S/ {orden.Total:N2}" +
                    (orden.CodigoCupon != null ? $" · Cupón {orden.CodigoCupon}" : string.Empty),
                    ActoresHistorial.Cliente, usuarioId);

                // 10. Vaciar carrito (salvo cobro atómico: se vacía solo tras pago OK/pendiente).
                if (!diferirFinalizacionCarrito)
                {
                _context.ItemsCarrito.RemoveRange(items);
                    carrito.CuponPedidoId = null;
                carrito.FechaActualizacion = DateTime.UtcNow;
                }

                await _context.SaveChangesAsync();
                await trx.CommitAsync();

                // Notificaciones solo cuando el pedido ya quedó “creado” para el comprador
                // (flujo legado). En cobro atómico se notifica al confirmar el pago.
                if (!diferirFinalizacionCarrito)
                {
                await _notificacionServicio.CrearAsync(
                    usuarioId,
                    TipoNotificacion.OrdenCreada,
                    $"Pedido {orden.NumeroOrden} creado",
                    $"Recibimos tu pedido. Total: S/ {orden.Total:N2}. Completa el pago para que los artesanos lo preparen.",
                    new { ordenId = orden.OrdenId, numeroOrden = orden.NumeroOrden });

                foreach (var sub in subordenesCreadas)
                {
                    var datosVendedor = await _context.Vendedores
                        .Where(v => v.VendedorId == sub.VendedorId)
                        .Select(v => new { v.UsuarioId, v.NombreTienda })
                        .FirstAsync();

                        // Solo notificación in-app: el correo al vendedor se envía
                        // cuando el pago queda confirmado (OrdenPagoServicio).
                    await _notificacionServicio.CrearAsync(
                        datosVendedor.UsuarioId,
                        TipoNotificacion.SubordenRecibida,
                        "Nuevo pedido recibido",
                            $"Recibiste el pedido {sub.NumeroSuborden} por S/ {sub.Subtotal:N2}. El cliente aún debe completar el pago.",
                            new { subordenId = sub.SubordenId, numeroSuborden = sub.NumeroSuborden });
                    }
                }

                _correoPedido?.Encolar(orden.OrdenId, PlantillaCorreo.PedidoRecibidoCliente);

                return await ObtenerMiOrdenAsync(usuarioId, orden.OrdenId);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                // A6: alguien más reservó/compró el mismo stock entre que lo
                // validamos y que intentamos confirmarlo. No se pierde nada:
                // la transacción se revierte completa (orden, suborden e
                // ítems no quedan creados) y pedimos reintentar.
                await trx.RollbackAsync();
                _logger.LogWarning(ex,
                    "Conflicto de stock concurrente en OrdenServicio.CrearInternoAsync para usuario {UsuarioId}",
                    usuarioId);
                return ResultadoOperacion<OrdenDto>.SetError(
                    "El stock o el cupón cambió mientras confirmabas. Actualiza tu carrito e inténtalo de nuevo.");
            }
            catch (Exception ex)
            {
                await trx.RollbackAsync();
                _logger.LogError(ex, "Error en OrdenServicio.CrearAsync");
                return ResultadoOperacion<OrdenDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<bool>> AnularReservaPendientePagoAsync(Guid usuarioId, Guid ordenId)
        {
            await using var trx = await _context.Database.BeginTransactionAsync();
            try
            {
                var orden = await _context.Ordenes
                    .Include(o => o.Subordenes)
                        .ThenInclude(s => s.Items)
                            .ThenInclude(i => i.Variante!)
                                .ThenInclude(v => v.Stock)
                    .FirstOrDefaultAsync(o => o.OrdenId == ordenId && o.ClienteId == usuarioId);

                if (orden == null)
                    return ResultadoOperacion<bool>.SetError("Orden no encontrada.");

                if (orden.Estado != TipoEstadoOrden.PendientePago)
                    return ResultadoOperacion<bool>.SetError("Solo se pueden anular órdenes en PendientePago.");

                foreach (var sub in orden.Subordenes)
                {
                    sub.Estado = TipoEstadoSuborden.Cancelada;
                    foreach (var item in sub.Items)
                    {
                        if (item.TipoProducto == TipoProducto.Patron) continue;
                        if (item.Variante?.Stock == null) continue;

                        item.Variante.Stock.CantidadReservada =
                            Math.Max(0, item.Variante.Stock.CantidadReservada - item.Cantidad);
                        item.Variante.Stock.CantidadDisponible += item.Cantidad;
                    }
                }

                if (orden.CuponPedidoId is int cuponId)
                {
                    var cupon = await _context.CuponesPedido
                        .FirstOrDefaultAsync(c => c.CuponPedidoId == cuponId);
                    if (cupon != null && cupon.UsosRealizados > 0)
                        cupon.UsosRealizados -= 1;
                }

                var txs = await _context.Transacciones
                    .Where(t => t.OrdenId == orden.OrdenId &&
                                (t.Estado == TipoEstadoTransaccion.Pendiente ||
                                 t.Estado == TipoEstadoTransaccion.Procesando ||
                                 t.Estado == TipoEstadoTransaccion.Fallida))
                    .ToListAsync();
                foreach (var t in txs)
                    t.Estado = TipoEstadoTransaccion.Cancelada;

                orden.Estado = TipoEstadoOrden.Cancelada;
                orden.MotivoCancelacion ??= "El pago no se completó; se liberó el stock reservado.";
                HistorialPedido.RegistrarOrden(
                    _context, orden, TipoEstadoOrden.Cancelada, "Pedido cancelado",
                    "El pago no se completó. Se liberó el stock reservado" +
                    (orden.CuponPedidoId != null ? " y el uso del cupón." : "."),
                    ActoresHistorial.Sistema);

                await _context.SaveChangesAsync();
                await trx.CommitAsync();
                _correoPedido?.Encolar(orden.OrdenId, PlantillaCorreo.PedidoCanceladoCliente, orden.MotivoCancelacion);
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                await trx.RollbackAsync();
                _logger.LogError(ex, "Error en OrdenServicio.AnularReservaPendientePagoAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<int> ExpirarReservasPendientePagoAsync(TimeSpan maxEdad)
        {
            var limite = DateTime.UtcNow - maxEdad;
            var pendientes = await _context.Ordenes.AsNoTracking()
                .Where(o => o.Estado == TipoEstadoOrden.PendientePago && o.Fecha < limite)
                .Select(o => new { o.OrdenId, o.ClienteId })
                .ToListAsync();

            var expiradas = 0;
            foreach (var o in pendientes)
            {
                var r = await AnularReservaPendientePagoAsync(o.ClienteId, o.OrdenId);
                if (r.Exito) expiradas++;
            }

            return expiradas;
        }

        public async Task<ResultadoOperacion<bool>> VaciarCarritoTrasCobroAsync(Guid usuarioId)
        {
            try
            {
                var carrito = await _context.Carritos
                    .FirstOrDefaultAsync(c => c.UsuarioId == usuarioId);
                if (carrito == null)
                    return ResultadoOperacion<bool>.SetExito(true);

                var items = await _context.ItemsCarrito
                    .Where(i => i.CarritoId == carrito.CarritoId)
                    .ToListAsync();
                if (items.Count > 0)
                    _context.ItemsCarrito.RemoveRange(items);

                carrito.CuponPedidoId = null;
                carrito.FechaActualizacion = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en OrdenServicio.VaciarCarritoTrasCobroAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<PaginacionRespuestaDto<OrdenListadoDto>>> ListarMisOrdenesAsync(
            Guid usuarioId, int pagina, int tamanioPagina, string? grupo = null, string? busqueda = null)
        {
            try
            {
                pagina = Math.Max(1, pagina);
                tamanioPagina = Math.Clamp(tamanioPagina, 1, 50);

                var baseQuery = FiltrarGrupoCliente(
                    _context.Ordenes.AsNoTracking().Where(o => o.ClienteId == usuarioId), grupo);

                var texto = busqueda?.Trim();
                if (!string.IsNullOrEmpty(texto))
                {
                    if (texto.Length > 60) texto = texto[..60];
                    var patron = "%" + texto.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
                    baseQuery = baseQuery.Where(o =>
                        EF.Functions.ILike(o.NumeroOrden, patron)
                        || o.Subordenes.Any(s => s.Items.Any(i => EF.Functions.ILike(i.NombreProducto, patron))));
                }

                var total = await baseQuery.CountAsync();

                var ordenes = await baseQuery
                    .OrderByDescending(o => o.Fecha)
                    .ThenByDescending(o => o.OrdenId)
                    .Skip((pagina - 1) * tamanioPagina)
                    .Take(tamanioPagina)
                    .Select(o => new
                    {
                        o.OrdenId,
                        o.NumeroOrden,
                        o.Total,
                        o.Estado,
                        o.Fecha,
                        TotalItems = o.Subordenes.SelectMany(s => s.Items).Sum(i => (int?)i.Cantidad) ?? 0,
                        TotalVendedores = o.Subordenes.Count
                    })
                    .ToListAsync();

                var items = ordenes.Select(o => new OrdenListadoDto
                {
                    OrdenId = o.OrdenId,
                    NumeroOrden = o.NumeroOrden,
                    Total = o.Total,
                    Estado = new EnumeracionDto((int)o.Estado, o.Estado.GetDescription()),
                    Fecha = o.Fecha,
                    TotalItems = o.TotalItems,
                    TotalVendedores = o.TotalVendedores
                }).ToList();

                return ResultadoOperacion<PaginacionRespuestaDto<OrdenListadoDto>>.SetExito(
                    new PaginacionRespuestaDto<OrdenListadoDto>
                    {
                        Items = items,
                        Pagina = pagina,
                        TamanioPagina = tamanioPagina,
                        TotalRegistros = total,
                        HayMas = pagina * tamanioPagina < total
                    });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en OrdenServicio.ListarMisOrdenesAsync");
                return ResultadoOperacion<PaginacionRespuestaDto<OrdenListadoDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        /// <summary>Grupos visibles para el cliente en "Mis compras".</summary>
        private static IQueryable<Orden> FiltrarGrupoCliente(IQueryable<Orden> q, string? grupo) => grupo switch
        {
            "por_pagar" => q.Where(o => o.Estado == TipoEstadoOrden.PendientePago),
            "en_curso" => q.Where(o => o.Estado == TipoEstadoOrden.Pagada
                                    || o.Estado == TipoEstadoOrden.EnPreparacion
                                    || o.Estado == TipoEstadoOrden.EnCamino
                                    || o.Estado == TipoEstadoOrden.Disputada),
            "entregadas" => q.Where(o => o.Estado == TipoEstadoOrden.Entregada),
            "canceladas" => q.Where(o => o.Estado == TipoEstadoOrden.Cancelada),
            _ => q,
        };

        public async Task<ResultadoOperacion<Dictionary<string, int>>> ResumenMisOrdenesAsync(Guid usuarioId)
        {
            try
            {
                var porEstado = await _context.Ordenes.AsNoTracking()
                    .Where(o => o.ClienteId == usuarioId)
                    .GroupBy(o => o.Estado)
                    .Select(g => new { Estado = g.Key, Total = g.Count() })
                    .ToListAsync();

                int Contar(params TipoEstadoOrden[] estados) =>
                    porEstado.Where(x => estados.Contains(x.Estado)).Sum(x => x.Total);

                return ResultadoOperacion<Dictionary<string, int>>.SetExito(new Dictionary<string, int>
                {
                    ["todas"] = porEstado.Sum(x => x.Total),
                    ["por_pagar"] = Contar(TipoEstadoOrden.PendientePago),
                    ["en_curso"] = Contar(TipoEstadoOrden.Pagada, TipoEstadoOrden.EnPreparacion,
                                          TipoEstadoOrden.EnCamino, TipoEstadoOrden.Disputada),
                    ["entregadas"] = Contar(TipoEstadoOrden.Entregada),
                    ["canceladas"] = Contar(TipoEstadoOrden.Cancelada),
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en OrdenServicio.ResumenMisOrdenesAsync");
                return ResultadoOperacion<Dictionary<string, int>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public Task<ResultadoOperacion<OrdenDto>> ObtenerMiOrdenAsync(Guid usuarioId, Guid ordenId)
            => ObtenerDetalleInternoAsync(ordenId, usuarioId, vistaAdmin: false);

        /// <summary>
        /// Detalle del pedido. La vista cliente NO expone comisiones ni montos de
        /// liquidación de las tiendas; la vista admin sí, más los datos del cliente.
        /// </summary>
        private async Task<ResultadoOperacion<OrdenDto>> ObtenerDetalleInternoAsync(
            Guid ordenId, Guid? clienteId, bool vistaAdmin)
        {
            try
            {
                var orden = await _context.Ordenes.AsSplitQuery()
                    .AsNoTracking()
                    .Include(o => o.Subordenes).ThenInclude(s => s.Vendedor)
                    .Include(o => o.Subordenes).ThenInclude(s => s.MetodoEnvio)
                    .Include(o => o.Subordenes).ThenInclude(s => s.Items)
                        .ThenInclude(it => it.Variante!).ThenInclude(v => v.Producto)
                    .Include(o => o.Subordenes).ThenInclude(s => s.Envios)
                    .Include(o => o.Historial)
                    .FirstOrDefaultAsync(o => o.OrdenId == ordenId
                        && (clienteId == null || o.ClienteId == clienteId));

                // Datos del comprador: el dueño ya los conoce; también se usan en admin.
                var datosCliente = orden != null
                    ? await _context.Usuarios.AsNoTracking()
                        .Where(u => u.UsuarioId == orden.ClienteId)
                        .Select(u => new
                        {
                            Nombre = (u.Persona.Nombres + " " + (u.Persona.ApellidoPaterno ?? "") + " " + (u.Persona.ApellidoMaterno ?? "")).Trim(),
                            u.Persona.NumeroDocumento,
                        })
                        .FirstOrDefaultAsync()
                    : null;

                var pago = orden != null
                    ? await _context.Transacciones.AsNoTracking()
                        .Where(t => t.OrdenId == orden.OrdenId)
                        .OrderByDescending(t => t.Estado == TipoEstadoTransaccion.Completada)
                        .ThenByDescending(t => t.Fecha)
                        .Select(t => new { t.MetodoPago, t.Proveedor })
                        .FirstOrDefaultAsync()
                    : null;

                if (orden == null)
                    return ResultadoOperacion<OrdenDto>.SetError("Orden no encontrada.");

                var direccion = DeserializarDireccion(orden.DireccionEnvio);
                CompletarEntrega(direccion, orden);

                // Sólo exponer el PDF del patrón cuando la orden está pagada o en un estado
                // posterior legítimo. OJO: usar una lista explícita, NO una comparación
                // numérica (Cancelada=6 y Disputada=7 son mayores que Pagada=2 y una orden
                // cancelada por un pago fallido NO debe dar acceso al archivo).
                var puedeDescargarPatron = EntregaPatron.PuedeDescargar(orden.Estado);

                var dto = new OrdenDto
                {
                    OrdenId = orden.OrdenId,
                    NumeroOrden = orden.NumeroOrden,
                    ClienteId = orden.ClienteId,
                    CorreoCliente = orden.CorreoCliente,
                    TelefonoCliente = orden.TelefonoCliente,
                    DireccionEnvio = direccion,
                    Subtotal = orden.Subtotal,
                    TotalEnvio = orden.TotalEnvio,
                    TotalDescuento = orden.TotalDescuento,
                    DescuentoCupon = orden.DescuentoCupon,
                    CodigoCupon = orden.CodigoCupon,
                    Total = orden.Total,
                    Estado = new EnumeracionDto((int)orden.Estado, orden.Estado.GetDescription()),
                    Fecha = orden.Fecha,
                    Notas = orden.Notas,
                    MotivoCancelacion = orden.MotivoCancelacion,
                    ModalidadEntrega = orden.ModalidadEntrega,
                    NombreCliente = datosCliente?.Nombre,
                    DocumentoCliente = vistaAdmin ? datosCliente?.NumeroDocumento : null,
                    MetodoPago = pago?.MetodoPago,
                    ProveedorPago = pago?.Proveedor,
                    Historial = MapearHistorial(orden),
                    Subordenes = orden.Subordenes
                        .OrderBy(s => s.NumeroSuborden)
                        .Select(s => new SubordenDto
                        {
                            SubordenId = s.SubordenId,
                            OrdenId = s.OrdenId,
                            VendedorId = s.VendedorId,
                            NombreTienda = s.Vendedor.NombreTienda,
                            SlugTienda = s.Vendedor.SlugTienda,
                            LogoTienda = s.Vendedor.LogoUrl,
                            WhatsappTienda = s.Vendedor.NumeroWhatsapp,
                            UbicacionTienda = UbicacionTienda(s.Vendedor),
                            DireccionTienda = s.Vendedor.Direccion,
                            ReferenciaTienda = s.Vendedor.ReferenciaDireccion,
                            NumeroSuborden = s.NumeroSuborden,
                            MetodoEnvio = s.MetodoEnvio?.Nombre,
                            Subtotal = s.Subtotal,
                            MontoEnvio = s.MontoEnvio,
                            MontoComision = vistaAdmin ? s.MontoComision : 0m,
                            MontoVendedor = vistaAdmin ? s.MontoVendedor : 0m,
                            TasaComision = vistaAdmin ? s.TasaComision : null,
                            Estado = new EnumeracionDto((int)s.Estado, s.Estado.GetDescription()),
                            FechaEnvio = s.FechaEnvio,
                            FechaEntrega = s.FechaEntrega,
                            CodigoSeguimiento = s.Envios.FirstOrDefault()?.NumeroSeguimiento,
                            CodigoOrdenAgencia = s.Envios.FirstOrDefault()?.CodigoOrdenAgencia,
                            ClaveRecojo = s.Envios.FirstOrDefault()?.ClaveRecojo,
                            DetallesEnvio = s.Envios.FirstOrDefault()?.Detalles,
                            TransportistaEnvio = s.Envios.FirstOrDefault()?.Transportista,
                            ComprobanteEnvioUrl = s.Envios.FirstOrDefault()?.ComprobanteUrl,
                            Items = s.Items
                                .OrderBy(i => i.ItemOrdenId)
                                .Select(i => new ItemOrdenDto
                                {
                                    ItemOrdenId = i.ItemOrdenId,
                                    SubordenId = i.SubordenId,
                                    VarianteId = i.VarianteId,
                                    ProductoId = i.Variante?.ProductoId,
                                    Slug = i.Variante?.Producto?.Slug,
                                    NombreProducto = i.NombreProducto,
                                    NombreVariante = i.NombreVariante,
                                    ImagenUrl = i.ImagenUrl,
                                    PrecioUnitario = i.PrecioUnitario,
                                    PrecioOriginal = i.PrecioOriginal,
                                    Cantidad = i.Cantidad,
                                    TotalLinea = i.TotalLinea,
                                    TipoProducto = new EnumeracionDto(
                                        (int)i.TipoProducto, i.TipoProducto.GetDescription()),
                                    ArchivoPatronUrl = puedeDescargarPatron ? EntregaPatron.Archivo(i) : null
                                }).ToList()
                        }).ToList()
                };

                return ResultadoOperacion<OrdenDto>.SetExito(dto);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en OrdenServicio.ObtenerDetalleInternoAsync");
                return ResultadoOperacion<OrdenDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        /// <summary>"Distrito, Provincia" (o la parte que tenga) de la tienda.</summary>
        internal static string? UbicacionTienda(TiendaVirtual.Dominio.Modelo.VendedorXqm.Vendedor? v)
        {
            if (v == null) return null;
            var partes = new[] { v.UbicacionDistrito, v.UbicacionProvincia, v.UbicacionDepartamento }
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p!.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            return partes.Count == 0 ? null : string.Join(", ", partes);
        }

        internal static List<OrdenHistorialDto> MapearHistorial(Orden orden, Guid? soloSubordenId = null)
        {
            var numeros = orden.Subordenes.ToDictionary(s => s.SubordenId, s => s.NumeroSuborden);
            return orden.Historial
                // El vendedor solo ve los hitos generales del pedido y los de su tienda.
                .Where(h => soloSubordenId == null || h.SubordenId == null || h.SubordenId == soloSubordenId)
                .OrderBy(h => h.Fecha).ThenBy(h => h.OrdenHistorialId)
                .Select(h => new OrdenHistorialDto
                {
                    Fecha = h.Fecha,
                    Estado = h.Estado,
                    Titulo = h.Titulo,
                    Detalle = h.Detalle,
                    Actor = h.Actor,
                    SubordenId = h.SubordenId,
                    NumeroSuborden = h.SubordenId != null && numeros.TryGetValue(h.SubordenId.Value, out var n) ? n : null,
                })
                .ToList();
        }

        // ─────────────────────────────────────────────────────
        // Registro de envío (vendedor)
        // ─────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<EnvioDto>> RegistrarEnvioSubordenAsync(
            Guid vendedorUsuarioId, Guid subordenId, RegistrarEnvioSubordenDto dto)
        {
            try
            {
                if (dto == null)
                    return ResultadoOperacion<EnvioDto>.SetError("Datos de envío requeridos.");

                var transportista = dto.Transportista?.Trim();
                var comprobante = dto.ComprobanteUrl?.Trim();
                if (string.IsNullOrWhiteSpace(transportista))
                    return ResultadoOperacion<EnvioDto>.SetError("Indica el transportista o courier.");
                if (string.IsNullOrWhiteSpace(comprobante))
                    return ResultadoOperacion<EnvioDto>.SetError("Sube el comprobante de envío.");

                var vendedor = await _context.Vendedores
                    .AsNoTracking()
                    .FirstOrDefaultAsync(v => v.UsuarioId == vendedorUsuarioId);
                if (vendedor == null)
                    return ResultadoOperacion<EnvioDto>.SetError("Vendedor no encontrado.");

                var suborden = await _context.Subordenes
                    .Include(s => s.Vendedor)
                    .Include(s => s.MetodoEnvio)
                    .Include(s => s.Envios)
                    .Include(s => s.Orden).ThenInclude(o => o.Cliente).ThenInclude(u => u.Persona)
                    .FirstOrDefaultAsync(s => s.SubordenId == subordenId && s.VendedorId == vendedor.VendedorId);

                if (suborden == null)
                    return ResultadoOperacion<EnvioDto>.SetError("Suborden no encontrada.");

                if (suborden.Estado != TipoEstadoSuborden.EnPreparacion)
                {
                    return ResultadoOperacion<EnvioDto>.SetError(
                        suborden.Estado == TipoEstadoSuborden.Pendiente
                            ? (suborden.Orden.Estado == TipoEstadoOrden.PendientePago
                                ? "El pedido aún no está pagado. Espera a que el cliente complete el pago."
                                : "Primero marca el pedido como en preparación.")
                            : "Solo puedes registrar envío de pedidos en preparación.");
                }

                if (suborden.Envios.Any())
                    return ResultadoOperacion<EnvioDto>.SetError("Este pedido ya tiene un envío registrado.");

                if (EsEntregaRecojo(suborden))
                {
                    return ResultadoOperacion<EnvioDto>.SetError(
                        "Este pedido es retiro en punto. Márcalo como listo para recoger, sin registrar envío.");
                }

                var metodoCodigo = suborden.MetodoEnvio?.Codigo?.Trim().ToUpperInvariant();
                var codigoOrdenAgencia = dto.CodigoOrdenAgencia?.Trim();
                var numeroSeguimiento = dto.NumeroSeguimiento?.Trim();
                var claveRecojo = dto.ClaveRecojo?.Trim();
                var detalles = dto.Detalles?.Trim();

                if (metodoCodigo == "SHALOM")
                {
                    if (string.IsNullOrWhiteSpace(numeroSeguimiento))
                        return ResultadoOperacion<EnvioDto>.SetError("Indica el número de seguimiento.");
                    if (string.IsNullOrWhiteSpace(codigoOrdenAgencia))
                        return ResultadoOperacion<EnvioDto>.SetError("Indica el código de orden de la agencia.");
                    if (string.IsNullOrWhiteSpace(claveRecojo))
                        return ResultadoOperacion<EnvioDto>.SetError("Indica la clave de recojo para el cliente.");
                }

                var envio = new Envio
                {
                    EnvioId = Guid.NewGuid(),
                    SubordenId = suborden.SubordenId,
                    Transportista = transportista,
                    CodigoOrdenAgencia = string.IsNullOrWhiteSpace(codigoOrdenAgencia)
                        ? null
                        : codigoOrdenAgencia,
                    NumeroSeguimiento = string.IsNullOrWhiteSpace(numeroSeguimiento)
                        ? null
                        : numeroSeguimiento,
                    ClaveRecojo = string.IsNullOrWhiteSpace(claveRecojo)
                        ? null
                        : claveRecojo,
                    Detalles = string.IsNullOrWhiteSpace(detalles)
                        ? null
                        : detalles,
                    ComprobanteUrl = comprobante,
                    MontoComprobante = dto.MontoComprobante
                };

                _context.Envios.Add(envio);
                suborden.Estado = TipoEstadoSuborden.EnCamino;
                suborden.FechaEnvio = DateTime.UtcNow;

                var detalleEnvio = string.Join(" · ", new[]
                {
                    $"{suborden.Vendedor.NombreTienda} ({suborden.NumeroSuborden})",
                    transportista,
                    string.IsNullOrWhiteSpace(envio.NumeroSeguimiento) ? null : $"Seguimiento {envio.NumeroSeguimiento}",
                }.Where(x => !string.IsNullOrWhiteSpace(x)));
                HistorialPedido.RegistrarSuborden(
                    _context, suborden, TipoEstadoSuborden.EnCamino, "Pedido enviado",
                    detalleEnvio, ActoresHistorial.Vendedor, vendedorUsuarioId);
                await _context.Entry(suborden.Orden).Collection(o => o.Subordenes).LoadAsync();
                HistorialPedido.RecalcularEstadoOrden(_context, suborden.Orden);

                await _context.SaveChangesAsync();

                await _notificacionServicio.CrearAsync(
                    suborden.Orden.ClienteId,
                    TipoNotificacion.SubordenEnCamino,
                    "Tu pedido está en camino",
                    $"El pedido {suborden.NumeroSuborden} de {suborden.Vendedor.NombreTienda} fue enviado." +
                    (string.IsNullOrWhiteSpace(envio.NumeroSeguimiento)
                        ? string.Empty
                        : $" Seguimiento: {envio.NumeroSeguimiento}.") +
                    (string.IsNullOrWhiteSpace(envio.ClaveRecojo)
                        ? string.Empty
                        : $" Clave: {envio.ClaveRecojo}."),
                    new { subordenId });
                _correoPedido?.Encolar(
                    suborden.OrdenId, PlantillaCorreo.PedidoEnviadoCliente, subordenId: suborden.SubordenId);

                return ResultadoOperacion<EnvioDto>.SetExito(envio.ToDto());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en OrdenServicio.RegistrarEnvioSubordenAsync");
                return ResultadoOperacion<EnvioDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────
        // Listo para recoger (recojo en tienda)
        // ─────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<bool>> MarcarListoParaRecogerAsync(
            Guid vendedorUsuarioId, Guid subordenId, MarcarListoParaRecogerDto? dto)
        {
            try
            {
                var vendedor = await _context.Vendedores
                    .AsNoTracking()
                    .FirstOrDefaultAsync(v => v.UsuarioId == vendedorUsuarioId);
                if (vendedor == null)
                    return ResultadoOperacion<bool>.SetError("Vendedor no encontrado.");

                var suborden = await _context.Subordenes
                    .Include(s => s.Vendedor)
                    .Include(s => s.MetodoEnvio)
                    .Include(s => s.Envios)
                    .Include(s => s.Orden).ThenInclude(o => o.Cliente).ThenInclude(u => u.Persona)
                    .FirstOrDefaultAsync(s => s.SubordenId == subordenId && s.VendedorId == vendedor.VendedorId);

                if (suborden == null)
                    return ResultadoOperacion<bool>.SetError("Suborden no encontrada.");

                if (!EsEntregaRecojo(suborden))
                {
                    return ResultadoOperacion<bool>.SetError(
                        "Solo aplica a pedidos con retiro en punto.");
                }

                if (suborden.Estado != TipoEstadoSuborden.EnPreparacion)
                {
                    return ResultadoOperacion<bool>.SetError(
                        suborden.Estado == TipoEstadoSuborden.Pendiente
                            ? (suborden.Orden.Estado == TipoEstadoOrden.PendientePago
                                ? "El pedido aún no está pagado."
                                : "Primero marca el pedido como en preparación.")
                            : "Solo puedes marcar listo para recoger pedidos en preparación.");
                }

                var detalles = dto?.Detalles?.Trim();

                suborden.Estado = TipoEstadoSuborden.EnCamino;
                suborden.FechaEnvio = DateTime.UtcNow;

                HistorialPedido.RegistrarSuborden(
                    _context, suborden, TipoEstadoSuborden.EnCamino, "Listo para recoger",
                    $"{suborden.Vendedor.NombreTienda} ({suborden.NumeroSuborden})" +
                    (string.IsNullOrWhiteSpace(detalles) ? string.Empty : $" · {detalles}"),
                    ActoresHistorial.Vendedor, vendedorUsuarioId);
                await _context.Entry(suborden.Orden).Collection(o => o.Subordenes).LoadAsync();
                HistorialPedido.RecalcularEstadoOrden(_context, suborden.Orden);

                await _context.SaveChangesAsync();

                var lugarRecojo = string.IsNullOrWhiteSpace(suborden.Orden.PuntoRecojoNombre)
                    ? "el punto de recojo"
                    : suborden.Orden.PuntoRecojoNombre;
                var mensajeDetalle = string.IsNullOrWhiteSpace(detalles)
                    ? $"Tu pedido {suborden.NumeroSuborden} de {suborden.Vendedor.NombreTienda} está listo para recoger en {lugarRecojo}."
                    : $"Tu pedido {suborden.NumeroSuborden} de {suborden.Vendedor.NombreTienda} está listo para recoger en {lugarRecojo}. {detalles}";

                await _notificacionServicio.CrearAsync(
                    suborden.Orden.ClienteId,
                    TipoNotificacion.SubordenEnCamino,
                    "Tu pedido está listo para recoger",
                    mensajeDetalle,
                    new { subordenId, recojoEnTienda = true, detalles });
                _correoPedido?.Encolar(
                    suborden.OrdenId, PlantillaCorreo.PedidoListoRecogerCliente, subordenId: suborden.SubordenId);

                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en OrdenServicio.MarcarListoParaRecogerAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────
        // Cambio de estado de suborden (vendedor)
        // ─────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<bool>> CambiarEstadoSubordenAsync(
            Guid vendedorUsuarioId, Guid subordenId, TipoEstadoSuborden nuevoEstado)
        {
            try
            {
                var vendedor = await _context.Vendedores
                    .AsNoTracking()
                    .FirstOrDefaultAsync(v => v.UsuarioId == vendedorUsuarioId);
                if (vendedor == null)
                    return ResultadoOperacion<bool>.SetError("Vendedor no encontrado.");

                var suborden = await _context.Subordenes
                    .Include(s => s.Vendedor)
                    .Include(s => s.Envios)
                    .Include(s => s.Orden).ThenInclude(o => o.Cliente).ThenInclude(u => u.Persona)
                    .FirstOrDefaultAsync(s => s.SubordenId == subordenId && s.VendedorId == vendedor.VendedorId);

                if (suborden == null)
                    return ResultadoOperacion<bool>.SetError("Suborden no encontrada.");

                var estadoAnterior = suborden.Estado;

                if (nuevoEstado == TipoEstadoSuborden.EnCamino)
                {
                    return ResultadoOperacion<bool>.SetError(
                        "Registra el envío con el comprobante para marcar el pedido en camino.");
                }

                if (nuevoEstado == TipoEstadoSuborden.EnPreparacion)
                {
                    if (estadoAnterior != TipoEstadoSuborden.Pendiente
                        || suborden.Orden.Estado is not (TipoEstadoOrden.Pagada or TipoEstadoOrden.EnPreparacion))
                        return ResultadoOperacion<bool>.SetError(
                            estadoAnterior == TipoEstadoSuborden.Pendiente
                                ? "El pedido aún no está pagado."
                                : "Solo puedes empezar a preparar un pedido pagado.");

                    suborden.Estado = TipoEstadoSuborden.EnPreparacion;
                    HistorialPedido.RegistrarSuborden(
                        _context, suborden, TipoEstadoSuborden.EnPreparacion, "Tienda preparando el pedido",
                        $"{suborden.Vendedor?.NombreTienda} ({suborden.NumeroSuborden})",
                        ActoresHistorial.Vendedor, vendedorUsuarioId);
                }
                else if (nuevoEstado == TipoEstadoSuborden.Entregada)
                {
                    if (estadoAnterior != TipoEstadoSuborden.EnCamino)
                        return ResultadoOperacion<bool>.SetError(
                            estadoAnterior == TipoEstadoSuborden.EnPreparacion
                                ? "Primero registra el envío o marca el pedido como listo para recoger."
                                : "Solo puedes marcar como entregado un pedido que ya está en camino o listo para recoger.");

                    suborden.Estado = nuevoEstado;
                    suborden.FechaEntrega = DateTime.UtcNow;
                    HistorialPedido.RegistrarSuborden(
                        _context, suborden, TipoEstadoSuborden.Entregada, "Pedido entregado",
                        $"{suborden.Vendedor?.NombreTienda} ({suborden.NumeroSuborden})",
                        ActoresHistorial.Vendedor, vendedorUsuarioId);
                }
                else
                {
                    return ResultadoOperacion<bool>.SetError("Cambio de estado no permitido.");
                }

                await _context.Entry(suborden.Orden).Collection(o => o.Subordenes).LoadAsync();
                HistorialPedido.RecalcularEstadoOrden(_context, suborden.Orden);

                if (nuevoEstado == TipoEstadoSuborden.Entregada)
                {
                    await _context.Vendedores
                        .Where(v => v.VendedorId == suborden.VendedorId)
                        .ExecuteUpdateAsync(s => s.SetProperty(v => v.TotalVentas, v => v.TotalVentas + 1));
                }

                await _context.SaveChangesAsync();

                var tienda = suborden.Vendedor?.NombreTienda ?? "la tienda";
                if (nuevoEstado == TipoEstadoSuborden.Entregada)
                {
                    await _notificacionServicio.CrearAsync(
                        suborden.Orden.ClienteId,
                        TipoNotificacion.SubordenEntregada,
                        "Tu pedido fue entregado",
                        $"Tu pedido {suborden.NumeroSuborden} de {tienda} figura como entregado.",
                        new { subordenId });
                }
                else
                {
                    await _notificacionServicio.CrearAsync(
                        suborden.Orden.ClienteId,
                        TipoNotificacion.SubordenEnPreparacion,
                        "Tu pedido está en preparación",
                        $"{tienda} empezó a preparar tu pedido {suborden.NumeroSuborden}.",
                        new { subordenId });
                }
                _correoPedido?.Encolar(
                    suborden.OrdenId,
                    nuevoEstado == TipoEstadoSuborden.Entregada
                        ? PlantillaCorreo.PedidoEntregadoCliente
                        : PlantillaCorreo.PedidoEnPreparacionCliente,
                    subordenId: suborden.SubordenId);

                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en OrdenServicio.CambiarEstadoSubordenAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────
        // Helpers
        // ─────────────────────────────────────────────────────
        private static bool EsEntregaRecojo(Suborden suborden) =>
            string.Equals(suborden.Orden?.ModalidadEntrega, "recojo", StringComparison.OrdinalIgnoreCase)
            || string.Equals(suborden.MetodoEnvio?.Codigo, "RECOJO", StringComparison.OrdinalIgnoreCase);

        private static (string Nombre, string Documento, string? Telefono, string? Error) ResolverRetiro(
            CrearOrdenDto dto, string nombreCuenta, string? documentoCuenta, string? telefonoCuenta)
        {
            if (!dto.RetiraOtraPersona)
            {
                var nombre = (nombreCuenta ?? string.Empty).Trim();
                var documento = new string((documentoCuenta ?? string.Empty).Where(char.IsAsciiLetterOrDigit).ToArray()).ToUpperInvariant();
                if (nombre.Length < 3)
                    return ("", "", null, "Tu cuenta no tiene un nombre para el retiro.");
                return (nombre, documento, telefonoCuenta, null);
            }

            var nombreOtro = Regex.Replace((dto.NombreReceptor ?? string.Empty).Trim(), @"\s+", " ");
            var dni = new string((dto.DniReceptor ?? string.Empty).Where(char.IsDigit).ToArray());
            var telefono = new string((dto.TelefonoReceptor ?? string.Empty).Where(char.IsDigit).ToArray());
            if (telefono.StartsWith("51") && telefono.Length == 11)
                telefono = telefono[2..];

            if (!Regex.IsMatch(nombreOtro, @"^[\p{L}][\p{L}'.\- ]{1,118}[\p{L}.]$")
                || nombreOtro.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length < 2)
                return ("", "", null, "Ingresa el nombre y apellidos de quien retira.");
            if (dni.Length != 8)
                return ("", "", null, "El DNI de quien retira debe tener 8 dígitos.");
            if (telefono.Length != 9 || telefono[0] != '9')
                return ("", "", null, "El celular de quien retira debe tener 9 dígitos y empezar con 9.");

            return (nombreOtro, dni, telefono, null);
        }

        /// <summary>Celular peruano: 9 dígitos que empiezan con 9 (acepta +51 / espacios). Si no es válido, null.</summary>
        private static string? NormalizarCelular(string? valor)
        {
            var digitos = new string((valor ?? string.Empty).Where(char.IsDigit).ToArray());
            if (digitos.Length == 11 && digitos.StartsWith("51")) digitos = digitos[2..];
            return digitos.Length == 9 && digitos[0] == '9' ? digitos : null;
        }

        private static string GenerarNumero(string prefijo)
        {
            // Formato: PREFIJO-yyMMdd-XXXXXX  (longitud ≤ 20)
            var sufijo = Guid.NewGuid().ToString("N").Substring(0, 6).ToUpper();
            return $"{prefijo}-{DateTime.UtcNow:yyMMdd}-{sufijo}";
        }

        private static void CompletarEntrega(DireccionSnapshotDto direccion, Orden orden)
        {
            if (string.IsNullOrWhiteSpace(direccion.ModalidadEntrega))
                direccion.ModalidadEntrega = orden.ModalidadEntrega;
            if (string.IsNullOrWhiteSpace(direccion.PuntoRecojoNombre))
                direccion.PuntoRecojoNombre = orden.PuntoRecojoNombre;
            if (string.IsNullOrWhiteSpace(direccion.HorarioRecojo))
                direccion.HorarioRecojo = orden.PuntoRecojoHorario;
            if (string.IsNullOrWhiteSpace(direccion.HorarioNota))
                direccion.HorarioNota = orden.HorarioRecojoNota;
            if (string.Equals(direccion.ModalidadEntrega, "recojo", StringComparison.OrdinalIgnoreCase)
                && string.IsNullOrWhiteSpace(direccion.Direccion))
                direccion.Direccion = orden.PuntoRecojoDireccion ?? "";
        }

        private static DireccionSnapshotDto DeserializarDireccion(string json)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(json))
                    return new DireccionSnapshotDto();

                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                return JsonSerializer.Deserialize<DireccionSnapshotDto>(json, options)
                       ?? new DireccionSnapshotDto();
            }
            catch
            {
                return new DireccionSnapshotDto();
            }
        }
    }
}
