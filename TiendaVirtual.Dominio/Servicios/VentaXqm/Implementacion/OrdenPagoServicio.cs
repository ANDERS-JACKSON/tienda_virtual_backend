using System.Data;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Modelo.PagoXqm;
using TiendaVirtual.Dominio.Modelo.VentaXqm;
using TiendaVirtual.Dominio.Opciones;
using TiendaVirtual.Dominio.Servicios.PagoXqm;
using TiendaVirtual.Dominio.Servicios.PagoXqm.Modelos;
using TiendaVirtual.Dominio.Servicios.SoporteXqm;
using TiendaVirtual.Dominio.Utilidad;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.Sistema;
using TiendaVirtual.Intercambio.Dto.VentaXqm;

namespace TiendaVirtual.Dominio.Servicios.VentaXqm.Implementacion
{
    public class OrdenPagoServicio : IOrdenPagoServicio
    {
        private readonly TiendaVirtualDbContext _context;
        private readonly ILogger<OrdenPagoServicio> _logger;
        private readonly INotificacionServicio _notificacionServicio;
        private readonly IProveedorPagoFactory _proveedorFactory;
        private readonly IOrdenServicio _ordenServicio;
        private readonly ICarritoServicio _carritoServicio;
        private readonly IEmailServicio _emailServicio;
        private readonly IzipayOpciones _izipay;
        private readonly MercadoPagoOpciones _mercadoPago;
        private readonly IHostEnvironment _env;
        private readonly string? _urlPublicaMedia;

        public OrdenPagoServicio(
            TiendaVirtualDbContext context,
            INotificacionServicio notificacionServicio,
            IProveedorPagoFactory proveedorFactory,
            IOrdenServicio ordenServicio,
            ICarritoServicio carritoServicio,
            IEmailServicio emailServicio,
            IOptions<IzipayOpciones> izipay,
            IOptions<MercadoPagoOpciones> mercadoPago,
            IHostEnvironment env,
            IConfiguration configuration,
            ILogger<OrdenPagoServicio> logger)
        {
            _context = context;
            _notificacionServicio = notificacionServicio;
            _proveedorFactory = proveedorFactory;
            _ordenServicio = ordenServicio;
            _carritoServicio = carritoServicio;
            _emailServicio = emailServicio;
            _izipay = izipay.Value;
            _mercadoPago = mercadoPago.Value;
            _env = env;
            _urlPublicaMedia = configuration["Media:UrlPublica"];
            _logger = logger;
        }

        public async Task<ResultadoOperacion<ConfiguracionCheckoutPagoDto>> ObtenerConfiguracionCheckoutAsync(
            Guid usuarioId)
        {
            try
            {
                var carrito = await _carritoServicio.ObtenerMiCarritoAsync(usuarioId);
                if (!carrito.Exito || carrito.Datos == null || carrito.Datos.TotalItems <= 0)
                    return ResultadoOperacion<ConfiguracionCheckoutPagoDto>.SetError(
                        "Tu carrito está vacío.");

                var proveedor = _proveedorFactory.ObtenerActivo();
                var prep = await proveedor.PrepararCheckoutAsync(new PreparacionCheckoutSolicitud
                {
                    TransaccionId = Guid.Empty,
                    Monto = carrito.Datos.Total,
                    Moneda = "PEN",
                    Concepto = "Checkout carrito",
                    EmailCliente = string.Empty,
                });

                return ResultadoOperacion<ConfiguracionCheckoutPagoDto>.SetExito(new ConfiguracionCheckoutPagoDto
                {
                    Proveedor = prep.CodigoProveedor,
                    PublicKey = prep.PublicKey,
                    RequiereTokenizacionCliente = prep.RequiereTokenizacionCliente,
                    PermiteConfirmacionDemo = prep.PermiteConfirmacionDemo,
                    MontoEstimado = carrito.Datos.Total,
                    Moneda = "PEN",
                });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Configuración de pago incompleta en ObtenerConfiguracionCheckoutAsync");
                return ResultadoOperacion<ConfiguracionCheckoutPagoDto>.SetError(ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en OrdenPagoServicio.ObtenerConfiguracionCheckoutAsync");
                return ResultadoOperacion<ConfiguracionCheckoutPagoDto>.SetError(
                    "Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        /// <summary>Usuarios con un cobro de carrito en curso (anti doble envío / doble cobro).</summary>
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, byte> _cobrosEnCurso = new();

        public async Task<ResultadoOperacion<ResultadoCobrarCarritoDto>> CobrarCarritoAsync(
            Guid usuarioId, CobrarCarritoDto dto)
        {
            // Un doble clic o reintento simultáneo crearía dos pedidos y dos cobros
            // (el carrito se vacía recién al final). Solo un cobro por usuario a la vez.
            if (!_cobrosEnCurso.TryAdd(usuarioId, 0))
                return ResultadoOperacion<ResultadoCobrarCarritoDto>.SetError(
                    "Ya estamos procesando tu pago. Espera unos segundos.");
            try
            {
                return await CobrarCarritoInternoAsync(usuarioId, dto);
            }
            finally
            {
                _cobrosEnCurso.TryRemove(usuarioId, out _);
            }
        }

        private async Task<ResultadoOperacion<ResultadoCobrarCarritoDto>> CobrarCarritoInternoAsync(
            Guid usuarioId, CobrarCarritoDto dto)
        {
            Guid? ordenIdCreada = null;
            try
            {
                var creada = await _ordenServicio.CrearReservandoParaCobroAsync(
                    usuarioId,
                    new CrearOrdenDto
                    {
                        DireccionId = dto.DireccionId,
                        RetiraOtraPersona = dto.RetiraOtraPersona,
                        NombreReceptor = dto.NombreReceptor,
                        DniReceptor = dto.DniReceptor,
                        TelefonoReceptor = dto.TelefonoReceptor,
                        ModalidadEntrega = dto.ModalidadEntrega,
                        PuntoRecojoId = dto.PuntoRecojoId,
                        HorarioRecojoNota = dto.HorarioRecojoNota,
                        MetodoEnvioId = dto.MetodoEnvioId,
                        Notas = dto.Notas,
                    });

                if (!creada.Exito || creada.Datos == null)
                    return ResultadoOperacion<ResultadoCobrarCarritoDto>.SetError(
                        creada.Mensaje ?? "No se pudo preparar el pedido para el cobro.");

                ordenIdCreada = creada.Datos.OrdenId;

                var inicio = await IniciarPagoAsync(usuarioId, new IniciarPagoOrdenDto
                {
                    OrdenId = creada.Datos.OrdenId,
                });

                if (!inicio.Exito || inicio.Datos == null)
                {
                    await _ordenServicio.AnularReservaPendientePagoAsync(usuarioId, creada.Datos.OrdenId);
                    return ResultadoOperacion<ResultadoCobrarCarritoDto>.SetError(
                        inicio.Mensaje ?? "No se pudo iniciar el cobro.");
                }

                // Izipay demo (solo Development): confirma sin tokenización.
                if (dto.ConfirmarDemo &&
                    inicio.Datos.PermiteConfirmacionDemo &&
                    !inicio.Datos.RequiereTokenizacionCliente)
                {
                    var demo = await ConfirmarPagoAsync(new ConfirmarPagoOrdenDto
                    {
                        TransaccionId = inicio.Datos.TransaccionId,
                        TransaccionProveedorId = $"IZIPAY-DEMO-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}",
                        MetodoPago = "TARJETA",
                        RespuestaProveedor = JsonSerializer.Serialize(new
                        {
                            demo = true,
                            proveedor = "IZIPAY",
                            exitosa = true,
                        }),
                        Exitosa = true,
                    }, usuarioId);

                    if (!demo.Exito || demo.Datos == null)
                    {
                        await _ordenServicio.AnularReservaPendientePagoAsync(usuarioId, creada.Datos.OrdenId);
                        return ResultadoOperacion<ResultadoCobrarCarritoDto>.SetError(
                            demo.Mensaje ?? "No se pudo confirmar el pago demo.");
                    }

                    await _ordenServicio.VaciarCarritoTrasCobroAsync(usuarioId);
                    return ResultadoOperacion<ResultadoCobrarCarritoDto>.SetExito(new ResultadoCobrarCarritoDto
                    {
                        OrdenId = creada.Datos.OrdenId,
                        NumeroOrden = creada.Datos.NumeroOrden,
                        TransaccionId = demo.Datos.TransaccionId,
                        Proveedor = demo.Datos.Proveedor,
                        TransaccionProveedorId = demo.Datos.TransaccionProveedorId,
                        Monto = demo.Datos.Monto,
                        MetodoPago = demo.Datos.MetodoPago,
                        MensajeUsuario = "Pago confirmado.",
                        Pagado = true,
                        Pendiente = false,
                    });
                }

                if (string.IsNullOrWhiteSpace(dto.Token) || string.IsNullOrWhiteSpace(dto.PaymentMethodId))
                {
                    await _ordenServicio.AnularReservaPendientePagoAsync(usuarioId, creada.Datos.OrdenId);
                    return ResultadoOperacion<ResultadoCobrarCarritoDto>.SetError(
                        "Falta el token de pago. Completa los datos en el formulario seguro.");
                }

                var procesado = await ProcesarPagoAsync(usuarioId, new ProcesarPagoOrdenDto
                {
                    TransaccionId = inicio.Datos.TransaccionId,
                    Token = dto.Token,
                    PaymentMethodId = dto.PaymentMethodId,
                    Installments = dto.Installments <= 0 ? 1 : dto.Installments,
                    IssuerId = dto.IssuerId,
                    PayerEmail = dto.PayerEmail,
                    IdentificationType = dto.IdentificationType,
                    IdentificationNumber = dto.IdentificationNumber,
                });

                if ((!procesado.Exito && procesado.Datos is not { Pendiente: true }) ||
                    procesado.Datos == null)
                {
                    await _ordenServicio.AnularReservaPendientePagoAsync(usuarioId, creada.Datos.OrdenId);
                    return ResultadoOperacion<ResultadoCobrarCarritoDto>.SetError(
                        procesado.Mensaje ?? procesado.Datos?.MensajeUsuario ??
                        "El pago fue rechazado. Tu carrito se mantiene intacto.");
                }

                // Pagado o pendiente de confirmación (webhook): el pedido ya existe;
                // vaciamos el carrito para no cobrar dos veces.
                await _ordenServicio.VaciarCarritoTrasCobroAsync(usuarioId);

                return ResultadoOperacion<ResultadoCobrarCarritoDto>.SetExito(new ResultadoCobrarCarritoDto
                {
                    OrdenId = creada.Datos.OrdenId,
                    NumeroOrden = creada.Datos.NumeroOrden,
                    TransaccionId = procesado.Datos.TransaccionId,
                    Proveedor = procesado.Datos.Proveedor,
                    TransaccionProveedorId = procesado.Datos.TransaccionProveedorId,
                    Monto = procesado.Datos.Monto,
                    MetodoPago = procesado.Datos.MetodoPago,
                    MensajeUsuario = procesado.Datos.MensajeUsuario,
                    Pagado = procesado.Datos.Pagado,
                    Pendiente = procesado.Datos.Pendiente,
                });
            }
            catch (Exception ex)
            {
                if (ordenIdCreada.HasValue)
                {
                    try
                    {
                        await _ordenServicio.AnularReservaPendientePagoAsync(usuarioId, ordenIdCreada.Value);
                    }
                    catch (Exception anularEx)
                    {
                        _logger.LogError(anularEx,
                            "No se pudo anular la reserva tras error en CobrarCarrito. OrdenId={OrdenId}",
                            ordenIdCreada);
                    }
                }

                _logger.LogError(ex, "Error en OrdenPagoServicio.CobrarCarritoAsync");
                return ResultadoOperacion<ResultadoCobrarCarritoDto>.SetError(
                    "Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<RespuestaInicioPagoOrdenDto>> IniciarPagoAsync(
            Guid usuarioId, IniciarPagoOrdenDto dto)
        {
            await using var trx = await _context.Database.BeginTransactionAsync();
            try
            {
                var orden = await _context.Ordenes
                    .FirstOrDefaultAsync(o => o.OrdenId == dto.OrdenId && o.ClienteId == usuarioId);

                if (orden == null)
                    return ResultadoOperacion<RespuestaInicioPagoOrdenDto>.SetError("Orden no encontrada.");

                if (orden.Estado != TipoEstadoOrden.PendientePago)
                    return ResultadoOperacion<RespuestaInicioPagoOrdenDto>.SetError(
                        "Solo se puede pagar una orden en estado PendientePago.");

                var proveedor = _proveedorFactory.ObtenerActivo();

                var transaccionExistente = await _context.Transacciones
                    .Where(t => t.OrdenId == orden.OrdenId &&
                                t.Tipo == TipoTransaccion.PagoOrden &&
                                (t.Estado == TipoEstadoTransaccion.Pendiente ||
                                 t.Estado == TipoEstadoTransaccion.Procesando))
                    .OrderByDescending(t => t.Fecha)
                    .FirstOrDefaultAsync();

                Transaccion transaccion;
                if (transaccionExistente != null &&
                    transaccionExistente.Monto == orden.Total &&
                    string.Equals(transaccionExistente.Proveedor, proveedor.CodigoProveedor, StringComparison.OrdinalIgnoreCase))
                {
                    transaccion = transaccionExistente;
                }
                else
                {
                    if (transaccionExistente != null)
                        transaccionExistente.Estado = TipoEstadoTransaccion.Cancelada;

                    transaccion = new Transaccion
                    {
                        TransaccionId = Guid.NewGuid(),
                        OrdenId = orden.OrdenId,
                        UsuarioId = usuarioId,
                        Proveedor = proveedor.CodigoProveedor,
                        Tipo = TipoTransaccion.PagoOrden,
                        Monto = orden.Total,
                        Estado = TipoEstadoTransaccion.Pendiente,
                        Fecha = DateTime.UtcNow,
                    };
                    _context.Transacciones.Add(transaccion);
                    await _context.SaveChangesAsync();
                }

                var prep = await proveedor.PrepararCheckoutAsync(new PreparacionCheckoutSolicitud
                {
                    TransaccionId = transaccion.TransaccionId,
                    Monto = transaccion.Monto,
                    Moneda = "PEN",
                    Concepto = $"Pedido {orden.NumeroOrden}",
                    EmailCliente = orden.CorreoCliente,
                });

                await trx.CommitAsync();

                return ResultadoOperacion<RespuestaInicioPagoOrdenDto>.SetExito(new RespuestaInicioPagoOrdenDto
                {
                    TransaccionId = transaccion.TransaccionId,
                    Monto = transaccion.Monto,
                    Moneda = "PEN",
                    Concepto = $"Pedido {orden.NumeroOrden}",
                    Proveedor = prep.CodigoProveedor,
                    FormToken = prep.FormToken,
                    PublicKey = prep.PublicKey,
                    RequiereTokenizacionCliente = prep.RequiereTokenizacionCliente,
                    PermiteConfirmacionDemo = prep.PermiteConfirmacionDemo,
                });
            }
            catch (InvalidOperationException ex)
            {
                await trx.RollbackAsync();
                _logger.LogWarning(ex, "Configuración de pago incompleta en IniciarPagoAsync");
                return ResultadoOperacion<RespuestaInicioPagoOrdenDto>.SetError(ex.Message);
            }
            catch (Exception ex)
            {
                await trx.RollbackAsync();
                _logger.LogError(ex, "Error en OrdenPagoServicio.IniciarPagoAsync");
                return ResultadoOperacion<RespuestaInicioPagoOrdenDto>.SetError(
                    "Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<ResultadoProcesarPagoOrdenDto>> ProcesarPagoAsync(
            Guid usuarioId, ProcesarPagoOrdenDto dto)
        {
            try
            {
                var transaccion = await _context.Transacciones
                    .FirstOrDefaultAsync(t => t.TransaccionId == dto.TransaccionId);

                if (transaccion == null)
                    return ResultadoOperacion<ResultadoProcesarPagoOrdenDto>.SetError("Transacción no encontrada.");

                if (transaccion.UsuarioId != usuarioId)
                    return ResultadoOperacion<ResultadoProcesarPagoOrdenDto>.SetError("No autorizado.");

                if (transaccion.Tipo != TipoTransaccion.PagoOrden)
                    return ResultadoOperacion<ResultadoProcesarPagoOrdenDto>.SetError("Tipo de transacción no válido.");

                if (transaccion.Estado == TipoEstadoTransaccion.Completada)
                    return ResultadoOperacion<ResultadoProcesarPagoOrdenDto>.SetExito(MapearProcesar(transaccion, pagado: true));

                if (transaccion.Estado is not (TipoEstadoTransaccion.Pendiente or TipoEstadoTransaccion.Procesando))
                    return ResultadoOperacion<ResultadoProcesarPagoOrdenDto>.SetError("Esta transacción ya no puede ser modificada.");

                var orden = await _context.Ordenes
                    .FirstOrDefaultAsync(o => o.OrdenId == transaccion.OrdenId);

                if (orden == null || orden.Estado != TipoEstadoOrden.PendientePago)
                    return ResultadoOperacion<ResultadoProcesarPagoOrdenDto>.SetError("La orden no admite cobro.");

                var proveedor = _proveedorFactory.ObtenerPorCodigo(transaccion.Proveedor);

                // Si ya hay un cobro en curso en el proveedor, no crear otro (anti doble cobro).
                if (transaccion.Estado == TipoEstadoTransaccion.Procesando &&
                    !string.IsNullOrWhiteSpace(transaccion.TransaccionProveedorId))
                {
                    var estado = await proveedor.ConsultarPagoAsync(transaccion.TransaccionProveedorId);
                    return await AplicarConsultaYMapearAsync(transaccion, estado, dto.PaymentMethodId);
                }

                if (transaccion.Estado == TipoEstadoTransaccion.Procesando)
                    return ResultadoOperacion<ResultadoProcesarPagoOrdenDto>.SetError(
                        "Ya hay un cobro en proceso. Espera unos segundos e intenta de nuevo.");

                var esYape = string.Equals(dto.PaymentMethodId, "yape", StringComparison.OrdinalIgnoreCase);
                if (!esYape &&
                    (string.IsNullOrWhiteSpace(dto.IdentificationType) ||
                     string.IsNullOrWhiteSpace(dto.IdentificationNumber)))
                {
                    return ResultadoOperacion<ResultadoProcesarPagoOrdenDto>.SetError(
                        "Para pagar con tarjeta indica tipo y número de documento.");
                }

                var email = string.IsNullOrWhiteSpace(dto.PayerEmail)
                    ? orden.CorreoCliente
                    : dto.PayerEmail;

                // Una sola clave por transacción → reintentos de red no generan otro cobro.
                var idempotencyKey = $"orden-{transaccion.TransaccionId:N}";

                transaccion.Estado = TipoEstadoTransaccion.Procesando;
                await _context.SaveChangesAsync();

                var notificationUrl = ObtenerNotificationUrlMercadoPago(proveedor.CodigoProveedor);

                var resultado = await proveedor.CrearPagoAsync(new SolicitudPagoDto
                {
                    TransaccionId = transaccion.TransaccionId,
                    IdempotencyKey = idempotencyKey,
                    Monto = transaccion.Monto,
                    Moneda = "PEN",
                    Descripcion = $"Pedido {orden.NumeroOrden}",
                    EmailPagador = email,
                    Token = dto.Token,
                    PaymentMethodId = dto.PaymentMethodId,
                    Installments = 1,
                    IssuerId = dto.IssuerId,
                    IdentificationType = dto.IdentificationType,
                    IdentificationNumber = dto.IdentificationNumber,
                    NotificationUrl = notificationUrl,
                });

                if (!string.IsNullOrEmpty(resultado.MensajeError) && resultado.IdPagoExterno == null)
                {
                    transaccion.Estado = TipoEstadoTransaccion.Fallida;
                    transaccion.RespuestaProveedor = resultado.RespuestaCruda;
                    await _context.SaveChangesAsync();
                    return ResultadoOperacion<ResultadoProcesarPagoOrdenDto>.SetError(resultado.MensajeError);
                }

                var monedaPagoOk = string.IsNullOrWhiteSpace(resultado.Moneda) ||
                    string.Equals(resultado.Moneda, "PEN", StringComparison.OrdinalIgnoreCase);
                if ((resultado.MontoConfirmado.HasValue &&
                    Math.Round(resultado.MontoConfirmado.Value, 2) != Math.Round(transaccion.Monto, 2)) ||
                    !monedaPagoOk)
                {
                    _logger.LogError(
                        "Discrepancia de monto MP. TransaccionId={Id} Esperado={Esperado} Recibido={Recibido}",
                        transaccion.TransaccionId, transaccion.Monto, resultado.MontoConfirmado);

                    if (!string.IsNullOrWhiteSpace(resultado.IdPagoExterno))
                    {
                        var reembolso = await proveedor.ReembolsarAsync(resultado.IdPagoExterno);
                        _logger.LogWarning(
                            "Reembolso por monto mismatch. Pago={Pago} Exito={Exito} Msg={Msg}",
                            resultado.IdPagoExterno, reembolso.Exitoso, reembolso.MensajeError);
                    }

                    transaccion.Estado = TipoEstadoTransaccion.Fallida;
                    transaccion.TransaccionProveedorId = resultado.IdPagoExterno;
                    transaccion.RespuestaProveedor = JsonSerializer.Serialize(new
                    {
                        alerta = "monto_o_moneda_mismatch",
                        esperado = transaccion.Monto,
                        recibido = resultado.MontoConfirmado,
                        moneda = resultado.Moneda,
                        crudo = resultado.RespuestaCruda,
                    });
                    await _context.SaveChangesAsync();
                    return ResultadoOperacion<ResultadoProcesarPagoOrdenDto>.SetError(
                        "El monto del pago no coincide con la orden. Contacta a soporte.");
                }

                // Aprobado sin monto informado: no se confía; queda en proceso y lo
                // confirma el webhook o la verificación (que consultan el pago real).
                if (resultado.Exitoso && !resultado.MontoConfirmado.HasValue)
                {
                    _logger.LogWarning(
                        "Pago aprobado sin monto informado; se deja en proceso. TransaccionId={Id}",
                        transaccion.TransaccionId);
                    transaccion.TransaccionProveedorId = resultado.IdPagoExterno;
                    transaccion.MetodoPago = resultado.MetodoPago ?? dto.PaymentMethodId;
                    transaccion.RespuestaProveedor = resultado.RespuestaCruda;
                    await _context.SaveChangesAsync();
                    return ResultadoOperacion<ResultadoProcesarPagoOrdenDto>.SetExito(MapearProcesar(
                        transaccion, pagado: false, pendiente: true,
                        statusDetail: "pending_review",
                        mensaje: "Estamos confirmando tu pago. Te avisaremos en unos minutos."));
                }

                if (resultado.Exitoso)
                {
                    var aplicado = await AplicarResultadoProveedorAsync(new ResultadoPagoVerificadoDto
                    {
                        TransaccionId = transaccion.TransaccionId,
                        IdPagoExterno = resultado.IdPagoExterno!,
                        Exitoso = true,
                        MontoConfirmado = resultado.MontoConfirmado!.Value,
                        MetodoPago = resultado.MetodoPago ?? dto.PaymentMethodId,
                        Moneda = resultado.Moneda,
                        EstadoExterno = resultado.EstadoExterno,
                        StatusDetail = resultado.StatusDetail,
                        RespuestaCruda = resultado.RespuestaCruda,
                    });

                    if (!aplicado.Exito || aplicado.Datos == null)
                        return ResultadoOperacion<ResultadoProcesarPagoOrdenDto>.SetError(
                            aplicado.Mensaje ?? "No se pudo confirmar el pago.");

                    return ResultadoOperacion<ResultadoProcesarPagoOrdenDto>.SetExito(
                        MapearProcesarDesdeOrdenDto(aplicado.Datos, resultado, pagado: true));
                }

                // Recargar tras posible race
                await _context.Entry(transaccion).ReloadAsync();
                if (transaccion.Estado == TipoEstadoTransaccion.Completada)
                    return ResultadoOperacion<ResultadoProcesarPagoOrdenDto>.SetExito(MapearProcesar(transaccion, true));

                transaccion.TransaccionProveedorId = resultado.IdPagoExterno;
                transaccion.MetodoPago = resultado.MetodoPago ?? dto.PaymentMethodId;
                transaccion.RespuestaProveedor = resultado.RespuestaCruda;
                transaccion.Estado = resultado.Pendiente
                    ? TipoEstadoTransaccion.Procesando
                    : TipoEstadoTransaccion.Fallida;
                transaccion.Fecha = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                var msg = resultado.Pendiente
                    ? MensajesRechazoMercadoPago.ParaUsuario(
                        resultado.StatusDetail ?? "pending_contingency",
                        resultado.MetodoPago ?? dto.PaymentMethodId)
                    : MensajesRechazoMercadoPago.ParaUsuario(
                        resultado.StatusDetail,
                        resultado.MetodoPago ?? dto.PaymentMethodId);
                var dtoOut = MapearProcesar(
                    transaccion,
                    pagado: false,
                    pendiente: resultado.Pendiente,
                    statusDetail: resultado.StatusDetail,
                    mensaje: msg);

                if (resultado.Pendiente)
                    return ResultadoOperacion<ResultadoProcesarPagoOrdenDto>.SetExito(dtoOut);

                return new ResultadoOperacion<ResultadoProcesarPagoOrdenDto>
                {
                    Exito = false,
                    Mensaje = msg,
                    Datos = dtoOut,
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en OrdenPagoServicio.ProcesarPagoAsync");
                return ResultadoOperacion<ResultadoProcesarPagoOrdenDto>.SetError(
                    "Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<TransaccionOrdenDto>> ConfirmarPagoAsync(
            ConfirmarPagoOrdenDto dto, Guid? usuarioIdSolicitante = null)
        {
            await using var trx = await _context.Database.BeginTransactionAsync();
            try
            {
                var transaccion = await _context.Transacciones
                    .FirstOrDefaultAsync(t => t.TransaccionId == dto.TransaccionId);

                if (transaccion == null)
                    return ResultadoOperacion<TransaccionOrdenDto>.SetError("Transacción no encontrada.");

                if (transaccion.Tipo != TipoTransaccion.PagoOrden)
                    return ResultadoOperacion<TransaccionOrdenDto>.SetError("Tipo de transacción no válido.");

                if (transaccion.Estado == TipoEstadoTransaccion.Completada)
                    return ResultadoOperacion<TransaccionOrdenDto>.SetExito(transaccion.ToOrdenDto());

                if (transaccion.Estado is not (TipoEstadoTransaccion.Pendiente or TipoEstadoTransaccion.Procesando))
                    return ResultadoOperacion<TransaccionOrdenDto>.SetError("Esta transacción ya no puede ser modificada.");

                // Mercado Pago NUNCA se confirma desde el frontend.
                if (string.Equals(transaccion.Proveedor, CodigoProveedorPago.MercadoPago, StringComparison.OrdinalIgnoreCase))
                {
                    return ResultadoOperacion<TransaccionOrdenDto>.SetError(
                        "Los pagos de Mercado Pago se confirman automáticamente. No uses este endpoint.");
                }

                var autorizado = false;
                if (usuarioIdSolicitante.HasValue)
                {
                    if (transaccion.UsuarioId != usuarioIdSolicitante.Value)
                        return ResultadoOperacion<TransaccionOrdenDto>.SetError("No autorizado para confirmar esta transacción.");

                    if (_izipay.PermitirConfirmacionDemo)
                    {
                        if (!_env.IsDevelopment())
                        {
                            _logger.LogCritical(
                                "Izipay:PermitirConfirmacionDemo=true fuera de Development. Bloqueado.");
                            return ResultadoOperacion<TransaccionOrdenDto>.SetError(
                                "Confirmación demo deshabilitada en este ambiente.");
                        }

                        autorizado = true;
                    }
                }

                if (!autorizado)
                {
                    transaccion.Estado = TipoEstadoTransaccion.Fallida;
                    transaccion.RespuestaProveedor = dto.RespuestaProveedor;
                    await _context.SaveChangesAsync();
                    await trx.CommitAsync();
                    return ResultadoOperacion<TransaccionOrdenDto>.SetError("La respuesta del pago no es válida.");
                }

                await trx.CommitAsync();

                return await AplicarResultadoProveedorAsync(new ResultadoPagoVerificadoDto
                {
                    TransaccionId = dto.TransaccionId,
                    IdPagoExterno = dto.TransaccionProveedorId,
                    Exitoso = dto.Exitosa,
                    MontoConfirmado = transaccion.Monto,
                    MetodoPago = dto.MetodoPago,
                    EstadoExterno = dto.Exitosa ? "approved" : "rejected",
                    RespuestaCruda = dto.RespuestaProveedor,
                });
            }
            catch (Exception ex)
            {
                await trx.RollbackAsync();
                _logger.LogError(ex, "Error en OrdenPagoServicio.ConfirmarPagoAsync");
                return ResultadoOperacion<TransaccionOrdenDto>.SetError(
                    "Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<TransaccionOrdenDto>> AplicarResultadoProveedorAsync(
            ResultadoPagoVerificadoDto resultado)
        {
            await using var trx = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                var transaccion = await _context.Transacciones
                    .FirstOrDefaultAsync(t => t.TransaccionId == resultado.TransaccionId);

                if (transaccion == null)
                    return ResultadoOperacion<TransaccionOrdenDto>.SetError("Transacción no encontrada.");

                if (transaccion.Tipo != TipoTransaccion.PagoOrden)
                    return ResultadoOperacion<TransaccionOrdenDto>.SetError("Tipo de transacción no válido.");

                if (EsReversoDePago(resultado.EstadoExterno, resultado.StatusDetail) &&
                    transaccion.Estado is TipoEstadoTransaccion.Completada or TipoEstadoTransaccion.Reembolsada)
                    return await AplicarReversoAsync(trx, transaccion, resultado);

                // Idempotencia: ya completada → OK sin reactivar ni renotificar.
                if (transaccion.Estado == TipoEstadoTransaccion.Completada)
                    return ResultadoOperacion<TransaccionOrdenDto>.SetExito(transaccion.ToOrdenDto());

                // Pago aprobado que llega tarde (el pedido ya se canceló por expiración o
                // reconciliación y el stock se liberó): no se puede reactivar el pedido,
                // así que se devuelve el dinero. Sin esto el cliente quedaba cobrado y sin pedido.
                if (resultado.Exitoso &&
                    transaccion.OrdenId.HasValue &&
                    !string.IsNullOrWhiteSpace(resultado.IdPagoExterno) &&
                    transaccion.Estado is TipoEstadoTransaccion.Pendiente or TipoEstadoTransaccion.Procesando
                        or TipoEstadoTransaccion.Cancelada or TipoEstadoTransaccion.Fallida &&
                    !(transaccion.RespuestaProveedor ?? string.Empty).Contains("monto_o_moneda_mismatch"))
                {
                    var estadoOrden = await _context.Ordenes
                        .Where(o => o.OrdenId == transaccion.OrdenId)
                        .Select(o => (TipoEstadoOrden?)o.Estado)
                        .FirstOrDefaultAsync();

                    if (estadoOrden != TipoEstadoOrden.PendientePago)
                        // Pedido cancelado, o ya pagado por otro cobro (doble cobro): se devuelve.
                        return await ReembolsarPagoTardioAsync(trx, transaccion, resultado);

                    // El pedido sigue esperando pago (p. ej. la transacción se marcó fallida por
                    // un corte de red, pero el cobro sí llegó): se aplica como pago normal.
                    if (transaccion.Estado is TipoEstadoTransaccion.Cancelada or TipoEstadoTransaccion.Fallida)
                        transaccion.Estado = TipoEstadoTransaccion.Procesando;
                }

                if (transaccion.Estado is not (TipoEstadoTransaccion.Pendiente or TipoEstadoTransaccion.Procesando))
                    return ResultadoOperacion<TransaccionOrdenDto>.SetError("Esta transacción ya no puede ser modificada.");

                // Mercado Pago siempre informa currency_id: si no viene, no se confía.
                var exigeMoneda = string.Equals(transaccion.Proveedor, CodigoProveedorPago.MercadoPago,
                    StringComparison.OrdinalIgnoreCase);
                var monedaOk = string.IsNullOrWhiteSpace(resultado.Moneda)
                    ? !exigeMoneda
                    : string.Equals(resultado.Moneda, "PEN", StringComparison.OrdinalIgnoreCase);
                if (!monedaOk ||
                    Math.Round(resultado.MontoConfirmado, 2) != Math.Round(transaccion.Monto, 2))
                {
                    _logger.LogError(
                        "Webhook/confirmación con monto o moneda distintos. TransaccionId={Id} Esperado={E} Recibido={R} Moneda={Moneda}",
                        transaccion.TransaccionId, transaccion.Monto, resultado.MontoConfirmado, resultado.Moneda);

                    if (!string.IsNullOrWhiteSpace(resultado.IdPagoExterno) &&
                        (resultado.Exitoso || resultado.Pendiente))
                    {
                        try
                        {
                            var proveedor = _proveedorFactory.ObtenerPorCodigo(transaccion.Proveedor);
                            var reembolso = await proveedor.ReembolsarAsync(resultado.IdPagoExterno);
                            _logger.LogWarning(
                                "Reembolso por monto mismatch (webhook). Pago={Pago} Exito={Exito}",
                                resultado.IdPagoExterno, reembolso.Exitoso);
                        }
                        catch (Exception refundEx)
                        {
                            _logger.LogError(refundEx, "No se pudo reembolsar pago con monto mismatch");
                        }
                    }

                    transaccion.Estado = TipoEstadoTransaccion.Fallida;
                    transaccion.TransaccionProveedorId = resultado.IdPagoExterno;
                    transaccion.RespuestaProveedor = JsonSerializer.Serialize(new
                    {
                        alerta = "monto_o_moneda_mismatch",
                        esperado = transaccion.Monto,
                        recibido = resultado.MontoConfirmado,
                        moneda = resultado.Moneda,
                        crudo = resultado.RespuestaCruda,
                    });
                    await _context.SaveChangesAsync();
                    await trx.CommitAsync();

                    if (transaccion.OrdenId.HasValue)
                    {
                        await _ordenServicio.AnularReservaPendientePagoAsync(
                            transaccion.UsuarioId, transaccion.OrdenId.Value);
                    }

                    return ResultadoOperacion<TransaccionOrdenDto>.SetError(
                        "Discrepancia de monto; pago no aplicado.");
                }

                if (resultado.Pendiente && !resultado.Exitoso)
                {
                    transaccion.Estado = TipoEstadoTransaccion.Procesando;
                    transaccion.TransaccionProveedorId = resultado.IdPagoExterno;
                    transaccion.MetodoPago = resultado.MetodoPago;
                    transaccion.RespuestaProveedor = resultado.RespuestaCruda;
                    transaccion.Fecha = DateTime.UtcNow;
                    await _context.SaveChangesAsync();
                    await trx.CommitAsync();
                    return ResultadoOperacion<TransaccionOrdenDto>.SetExito(transaccion.ToOrdenDto());
                }

                transaccion.TransaccionProveedorId = resultado.IdPagoExterno;
                transaccion.MetodoPago = resultado.MetodoPago;
                transaccion.RespuestaProveedor = resultado.RespuestaCruda;
                transaccion.Estado = resultado.Exitoso
                    ? TipoEstadoTransaccion.Completada
                    : TipoEstadoTransaccion.Fallida;
                transaccion.Fecha = DateTime.UtcNow;

                string? tituloCliente = null;
                string? cuerpoCliente = null;
                var pagoRechazado = !resultado.Exitoso && !resultado.Pendiente;

                if (resultado.Exitoso && transaccion.OrdenId.HasValue)
                {
                    (tituloCliente, cuerpoCliente, _) =
                        await ActivarOrdenTrasPagoAsync(transaccion.OrdenId.Value);
                }

                await _context.SaveChangesAsync();
                await trx.CommitAsync();

                // Pendiente → rechazado (webhook): liberar stock y cancelar orden.
                if (pagoRechazado && transaccion.OrdenId.HasValue)
                {
                    await _ordenServicio.AnularReservaPendientePagoAsync(
                        transaccion.UsuarioId, transaccion.OrdenId.Value);

                    await _notificacionServicio.CrearAsync(
                        transaccion.UsuarioId,
                        TipoNotificacion.OrdenCanceladaAdmin,
                        "Pago no acreditado",
                        "Tu pago no fue aprobado. El pedido se canceló y el stock quedó libre. Puedes volver a comprar cuando quieras.",
                        new { ordenId = transaccion.OrdenId });
                }

                if (tituloCliente != null && cuerpoCliente != null && transaccion.OrdenId.HasValue)
                {
                    await _notificacionServicio.CrearAsync(
                        transaccion.UsuarioId,
                        TipoNotificacion.OrdenPagada,
                        tituloCliente,
                        cuerpoCliente,
                        new { ordenId = transaccion.OrdenId });

                    await NotificarVendedoresYCorreosTrasPagoAsync(transaccion.OrdenId.Value);
                }

                return ResultadoOperacion<TransaccionOrdenDto>.SetExito(transaccion.ToOrdenDto());
            }
            catch (PostgresException pgEx) when (pgEx.SqlState is "40001" or "40P01")
            {
                await trx.RollbackAsync();
                _logger.LogWarning(pgEx,
                    "Conflicto de concurrencia (serialización) al aplicar resultado de pago. TransaccionId={Id}",
                    resultado.TransaccionId);

                var actual = await _context.Transacciones.AsNoTracking()
                    .FirstOrDefaultAsync(t => t.TransaccionId == resultado.TransaccionId);

                return actual != null
                    ? ResultadoOperacion<TransaccionOrdenDto>.SetExito(actual.ToOrdenDto())
                    : ResultadoOperacion<TransaccionOrdenDto>.SetError(
                        "No se pudo confirmar el pago. Intenta de nuevo.");
            }
            catch (DbUpdateException ex) when (EsConflictoDeConcurrencia(ex))
            {
                await trx.RollbackAsync();
                _logger.LogWarning(ex,
                    "Conflicto de concurrencia al aplicar resultado de pago (otro proceso ganó la carrera). TransaccionId={Id}",
                    resultado.TransaccionId);

                var actual = await _context.Transacciones.AsNoTracking()
                    .FirstOrDefaultAsync(t => t.TransaccionId == resultado.TransaccionId);

                return actual != null
                    ? ResultadoOperacion<TransaccionOrdenDto>.SetExito(actual.ToOrdenDto())
                    : ResultadoOperacion<TransaccionOrdenDto>.SetError(
                        "No se pudo confirmar el pago. Intenta de nuevo.");
            }
            catch (Exception ex)
            {
                await trx.RollbackAsync();
                _logger.LogError(ex, "Error en OrdenPagoServicio.AplicarResultadoProveedorAsync");
                return ResultadoOperacion<TransaccionOrdenDto>.SetError(
                    "Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<int> ReconciliarPagosPendientesAsync()
        {
            var maxEdad = TimeSpan.FromHours(24);
            var limite = DateTime.UtcNow - maxEdad;

            var pendientes = await _context.Ordenes.AsNoTracking()
                .Where(o => o.Estado == TipoEstadoOrden.PendientePago && o.Fecha < limite)
                .Select(o => new { o.OrdenId, o.ClienteId, o.Fecha })
                .ToListAsync();

            // Si el proveedor no responde, no se cancela a ciegas (el pago podría estar
            // aprobado): se reintenta en el próximo ciclo hasta este límite.
            var limiteSinRespuesta = DateTime.UtcNow - TimeSpan.FromDays(3);
            var cerradas = 0;
            foreach (var o in pendientes)
            {
                try
                {
                    var tx = await _context.Transacciones
                        .AsNoTracking()
                        .Where(t => t.OrdenId == o.OrdenId && t.Tipo == TipoTransaccion.PagoOrden)
                        .OrderByDescending(t => t.Fecha)
                        .FirstOrDefaultAsync();

                    if (tx != null &&
                        !string.IsNullOrWhiteSpace(tx.TransaccionProveedorId) &&
                        tx.Estado is TipoEstadoTransaccion.Pendiente or TipoEstadoTransaccion.Procesando)
                    {
                        var proveedor = _proveedorFactory.ObtenerPorCodigo(tx.Proveedor);
                        var estado = await proveedor.ConsultarPagoAsync(tx.TransaccionProveedorId);
                        if (estado.ConsultaFallida && o.Fecha > limiteSinRespuesta)
                        {
                            _logger.LogWarning(
                                "Reconciliación: el proveedor no respondió para {OrdenId}; se reintentará.", o.OrdenId);
                            continue;
                        }
                        if (!estado.ConsultaFallida)
                        {
                            if (estado.Exitoso)
                            {
                                await AplicarResultadoProveedorAsync(new ResultadoPagoVerificadoDto
                                {
                                    TransaccionId = tx.TransaccionId,
                                    IdPagoExterno = estado.IdPagoExterno ?? tx.TransaccionProveedorId,
                                    Exitoso = true,
                                    MontoConfirmado = estado.MontoConfirmado ?? tx.Monto,
                                    MetodoPago = estado.MetodoPago,
                                    Moneda = estado.Moneda,
                                    EstadoExterno = estado.EstadoExterno,
                                    StatusDetail = estado.StatusDetail,
                                    RespuestaCruda = estado.RespuestaCruda,
                                });
                                cerradas++;
                                continue;
                            }

                            if (estado.Pendiente)
                                await proveedor.CancelarPagoAsync(tx.TransaccionProveedorId);
                        }
                    }

                    var anulado = await _ordenServicio.AnularReservaPendientePagoAsync(o.ClienteId, o.OrdenId);
                    if (anulado.Exito) cerradas++;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex,
                        "No se pudo reconciliar el pedido PendientePago {OrdenId}",
                        o.OrdenId);
                }
            }

            return cerradas;
        }

        /// <summary>
        /// Reembolsa un cobro aprobado sobre una transacción ya cancelada/fallida.
        /// Idempotente: tras el primer intento la transacción queda Reembolsada
        /// (o con alerta registrada si el proveedor no pudo reembolsar).
        /// </summary>
        private async Task<ResultadoOperacion<TransaccionOrdenDto>> ReembolsarPagoTardioAsync(
            Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction trx,
            Transaccion transaccion,
            ResultadoPagoVerificadoDto resultado)
        {
            var proveedor = _proveedorFactory.ObtenerPorCodigo(transaccion.Proveedor);
            ResultadoReembolsoDto? reembolso = null;
            try
            {
                reembolso = await proveedor.ReembolsarAsync(resultado.IdPagoExterno!);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Fallo al reembolsar pago tardío. Pago={Pago}", resultado.IdPagoExterno);
            }

            var ok = reembolso?.Exitoso == true;
            _logger.LogCritical(
                "Pago aprobado sobre pedido ya cancelado. TransaccionId={Id} Pago={Pago} Monto={Monto} Reembolsado={Ok}",
                transaccion.TransaccionId, resultado.IdPagoExterno, resultado.MontoConfirmado, ok);

            transaccion.TransaccionProveedorId = resultado.IdPagoExterno;
            transaccion.MetodoPago = resultado.MetodoPago ?? transaccion.MetodoPago;
            transaccion.Fecha = DateTime.UtcNow;
            transaccion.RespuestaProveedor = JsonSerializer.Serialize(new
            {
                alerta = ok ? "pago_tardio_reembolsado" : "pago_tardio_reembolso_pendiente",
                monto = resultado.MontoConfirmado,
                errorReembolso = reembolso?.MensajeError,
                crudo = resultado.RespuestaCruda,
            });
            // Si el proveedor no pudo reembolsar se conserva el estado: el siguiente
            // aviso/consulta del mismo pago reintenta el reembolso (no hay doble devolución).
            if (ok) transaccion.Estado = TipoEstadoTransaccion.Reembolsada;

            if (transaccion.OrdenId.HasValue)
            {
                var orden = await _context.Ordenes.FirstOrDefaultAsync(o => o.OrdenId == transaccion.OrdenId);
                if (orden != null)
                {
                    HistorialPedido.RegistrarOrden(
                        _context, orden, orden.Estado,
                        ok ? "Pago tardío reembolsado" : "Pago tardío por reembolsar",
                        ok
                            ? "El pago se acreditó después de cancelar el pedido y se devolvió automáticamente."
                            : "El pago se acreditó después de cancelar el pedido. Se debe reembolsar manualmente.",
                        ActoresHistorial.Pasarela);
                }
            }

            await _context.SaveChangesAsync();
            await trx.CommitAsync();

            await _notificacionServicio.CrearAsync(
                transaccion.UsuarioId,
                TipoNotificacion.OrdenCanceladaAdmin,
                "Devolución de tu pago",
                ok
                    ? "Tu pago se acreditó después de que el pedido expiró, así que lo devolvimos. Verás el reembolso en tu medio de pago."
                    : "Tu pago se acreditó después de que el pedido expiró. Nuestro equipo lo devolverá en breve.",
                new { ordenId = transaccion.OrdenId });

            return ResultadoOperacion<TransaccionOrdenDto>.SetExito(transaccion.ToOrdenDto());
        }

        private static bool EsConflictoDeConcurrencia(DbUpdateException ex)
        {
            // PostgreSQL: 40001 = serialization_failure, 40P01 = deadlock_detected
            return ex.InnerException is PostgresException pgEx &&
                   (pgEx.SqlState == "40001" || pgEx.SqlState == "40P01");
        }

        private static bool EsReversoDePago(string? estadoExterno, string? statusDetail)
        {
            var estado = (estadoExterno ?? string.Empty).Trim().ToLowerInvariant();
            if (estado is "refunded" or "charged_back")
                return true;

            var detalle = (statusDetail ?? string.Empty).Trim().ToLowerInvariant();
            return detalle is "partially_refunded";
        }

        /// <summary>
        /// Reembolso o chargeback de Mercado Pago sobre un pago ya acreditado:
        /// marca la transacción como reembolsada y la orden como disputada.
        /// No libera stock solo (el pedido pudo haberse preparado o enviado).
        /// </summary>
        private async Task<ResultadoOperacion<TransaccionOrdenDto>> AplicarReversoAsync(
            Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction trx,
            Transaccion transaccion,
            ResultadoPagoVerificadoDto resultado)
        {
            if (transaccion.Estado == TipoEstadoTransaccion.Reembolsada)
                return ResultadoOperacion<TransaccionOrdenDto>.SetExito(transaccion.ToOrdenDto());

            transaccion.Estado = TipoEstadoTransaccion.Reembolsada;
            transaccion.TransaccionProveedorId = resultado.IdPagoExterno;
            transaccion.RespuestaProveedor = resultado.RespuestaCruda;
            transaccion.Fecha = DateTime.UtcNow;

            if (transaccion.OrdenId.HasValue)
            {
                var orden = await _context.Ordenes.FirstOrDefaultAsync(o => o.OrdenId == transaccion.OrdenId);
                if (orden != null &&
                    orden.Estado is not (TipoEstadoOrden.Cancelada or TipoEstadoOrden.Disputada))
                {
                    orden.Estado = TipoEstadoOrden.Disputada;
                    HistorialPedido.RegistrarOrden(
                        _context, orden, TipoEstadoOrden.Disputada, "Pago revertido",
                        $"Mercado Pago reportó {(resultado.EstadoExterno ?? "un reverso")}. Revisar el pedido.",
                        ActoresHistorial.Pasarela);
                }
            }

            await _context.SaveChangesAsync();
            await trx.CommitAsync();

            if (transaccion.OrdenId.HasValue)
            {
                await _notificacionServicio.CrearAsync(
                    transaccion.UsuarioId,
                    TipoNotificacion.OrdenCanceladaAdmin,
                    "Pago revertido",
                    "Mercado Pago reportó un reembolso o contracargo. Revisaremos tu pedido.",
                    new { ordenId = transaccion.OrdenId });
            }

            _logger.LogWarning(
                "Reverso de pago aplicado. TransaccionId={Id} EstadoExterno={Estado} OrdenId={OrdenId}",
                transaccion.TransaccionId, resultado.EstadoExterno, transaccion.OrdenId);

            return ResultadoOperacion<TransaccionOrdenDto>.SetExito(transaccion.ToOrdenDto());
        }

        public async Task<ResultadoOperacion<ResultadoVerificarPagoOrdenDto>> VerificarPagoOrdenAsync(
            Guid usuarioId, VerificarPagoOrdenDto dto)
        {
            try
            {
                var orden = await _context.Ordenes
                    .FirstOrDefaultAsync(o => o.OrdenId == dto.OrdenId && o.ClienteId == usuarioId);

                if (orden == null)
                    return ResultadoOperacion<ResultadoVerificarPagoOrdenDto>.SetError("Orden no encontrada.");

                var proveedor = _proveedorFactory.ObtenerActivo();
                var prep = await proveedor.PrepararCheckoutAsync(new PreparacionCheckoutSolicitud
                {
                    TransaccionId = Guid.Empty,
                    Monto = orden.Total,
                    Moneda = "PEN",
                    Concepto = $"Pedido {orden.NumeroOrden}",
                    EmailCliente = orden.CorreoCliente ?? string.Empty,
                });

                ResultadoVerificarPagoOrdenDto BaseDto(
                    bool pagado,
                    bool pendiente,
                    bool puedeReintentar,
                    string mensaje,
                    Guid? txId = null) => new()
                {
                    OrdenId = orden.OrdenId,
                    NumeroOrden = orden.NumeroOrden,
                    Pagado = pagado,
                    Pendiente = pendiente,
                    PuedeReintentarCobro = puedeReintentar,
                    MensajeUsuario = mensaje,
                    TransaccionId = txId,
                    Monto = orden.Total,
                    Proveedor = prep.CodigoProveedor,
                    PublicKey = prep.PublicKey,
                    RequiereTokenizacionCliente = prep.RequiereTokenizacionCliente,
                    PermiteConfirmacionDemo = prep.PermiteConfirmacionDemo,
                    Moneda = "PEN",
                };

                if (orden.Estado == TipoEstadoOrden.Pagada ||
                    orden.Estado == TipoEstadoOrden.EnPreparacion ||
                    orden.Estado == TipoEstadoOrden.EnCamino ||
                    orden.Estado == TipoEstadoOrden.Entregada)
                {
                    return ResultadoOperacion<ResultadoVerificarPagoOrdenDto>.SetExito(
                        BaseDto(true, false, false, "El pago de este pedido ya está confirmado."));
                }

                if (orden.Estado != TipoEstadoOrden.PendientePago)
                    return ResultadoOperacion<ResultadoVerificarPagoOrdenDto>.SetError(
                        "Este pedido no admite cobro.");

                var transaccion = await _context.Transacciones
                    .Where(t => t.OrdenId == orden.OrdenId &&
                                t.Tipo == TipoTransaccion.PagoOrden &&
                                (t.Estado == TipoEstadoTransaccion.Pendiente ||
                                 t.Estado == TipoEstadoTransaccion.Procesando ||
                                 t.Estado == TipoEstadoTransaccion.Fallida))
                    .OrderByDescending(t => t.Fecha)
                    .FirstOrDefaultAsync();

                // Cobro en curso en MP → solo consultar (nunca crear otro).
                if (transaccion is { Estado: TipoEstadoTransaccion.Procesando } &&
                    !string.IsNullOrWhiteSpace(transaccion.TransaccionProveedorId))
                {
                    var estado = await proveedor.ConsultarPagoAsync(transaccion.TransaccionProveedorId);
                    if (estado.ConsultaFallida)
                    {
                        return ResultadoOperacion<ResultadoVerificarPagoOrdenDto>.SetExito(
                            BaseDto(false, true, false,
                                "No pudimos verificar el estado de tu pago en este momento. Intenta de nuevo en unos segundos.",
                                transaccion.TransaccionId));
                    }

                    var aplicado = await AplicarConsultaYMapearAsync(
                        transaccion, estado, transaccion.MetodoPago ?? "yape");

                    await _context.Entry(orden).ReloadAsync();

                    if (aplicado.Datos?.Pagado == true || orden.Estado != TipoEstadoOrden.PendientePago)
                    {
                        return ResultadoOperacion<ResultadoVerificarPagoOrdenDto>.SetExito(
                            BaseDto(true, false, false,
                                "Pago acreditado correctamente.", transaccion.TransaccionId));
                    }

                    if (aplicado.Datos?.Pendiente == true || estado.Pendiente)
                    {
                        // No cancelar aquí: pending_contingency puede demorar (docs MP).
                        // Solo consultar; el webhook o un reintento de verificación actualizan.
                        var msgPendiente = MensajesRechazoMercadoPago.ParaUsuario(
                            estado.StatusDetail,
                            estado.MetodoPago ?? transaccion.MetodoPago);

                        return ResultadoOperacion<ResultadoVerificarPagoOrdenDto>.SetExito(
                            BaseDto(false, true, false, msgPendiente, transaccion.TransaccionId));
                    }

                    // Rechazado tras consulta → la orden puede haberse anulado; recargar.
                    await _context.Entry(orden).ReloadAsync();
                    if (orden.Estado != TipoEstadoOrden.PendientePago)
                    {
                        return ResultadoOperacion<ResultadoVerificarPagoOrdenDto>.SetExito(
                            BaseDto(false, false, false,
                                aplicado.Mensaje ?? "El pago no fue aprobado. El pedido quedó cancelado.",
                                transaccion.TransaccionId));
                    }

                    return ResultadoOperacion<ResultadoVerificarPagoOrdenDto>.SetExito(
                        BaseDto(false, false, true,
                            aplicado.Mensaje ?? "El pago anterior no se completó. Puedes intentar de nuevo.",
                            transaccion.TransaccionId));
                }

                // Procesando sin id externo (fallo de red a mitad): liberar para reintento seguro.
                if (transaccion is { Estado: TipoEstadoTransaccion.Procesando } &&
                    string.IsNullOrWhiteSpace(transaccion.TransaccionProveedorId))
                {
                    transaccion.Estado = TipoEstadoTransaccion.Fallida;
                    transaccion.Fecha = DateTime.UtcNow;
                    await _context.SaveChangesAsync();
                }

                return ResultadoOperacion<ResultadoVerificarPagoOrdenDto>.SetExito(
                    BaseDto(false, false, true,
                        "Puedes completar el pago de este pedido.",
                        transaccion?.TransaccionId));
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Configuración de pago incompleta en VerificarPagoOrdenAsync");
                return ResultadoOperacion<ResultadoVerificarPagoOrdenDto>.SetError(ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en OrdenPagoServicio.VerificarPagoOrdenAsync");
                return ResultadoOperacion<ResultadoVerificarPagoOrdenDto>.SetError(
                    "Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        private async Task NotificarVendedoresYCorreosTrasPagoAsync(Guid ordenId)
        {
            try
            {
                var orden = await _context.Ordenes
                    .Include(o => o.Cliente).ThenInclude(c => c.Persona)
                    .Include(o => o.Subordenes).ThenInclude(s => s.Vendedor)
                    .Include(o => o.Subordenes).ThenInclude(s => s.Items)
                    .Include(o => o.Subordenes).ThenInclude(s => s.MetodoEnvio)
                    .Include(o => o.Transacciones)
                    .FirstOrDefaultAsync(o => o.OrdenId == ordenId);

                if (orden == null) return;

                var persona = orden.Cliente?.Persona;
                var nombreCliente = persona != null
                    ? string.Join(" ", new[] { persona.Nombres, persona.ApellidoPaterno, persona.ApellidoMaterno }
                        .Where(s => !string.IsNullOrWhiteSpace(s)))
                    : "Cliente";

                var correoCliente = orden.CorreoCliente
                    ?? await _context.Usuarios
                        .Where(u => u.UsuarioId == orden.ClienteId)
                        .Select(u => u.Correo)
                        .FirstOrDefaultAsync();

                var detalleCliente = ConstruirDetallePedidoHtml(orden, nombreCliente, orden.Subordenes.SelectMany(s => s.Items));

                if (!string.IsNullOrWhiteSpace(correoCliente))
                {
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            await _emailServicio.EnviarAsync(
                                correoCliente!,
                                nombreCliente,
                                PlantillaCorreo.PedidoPagadoCliente,
                                new Dictionary<string, string>
                                {
                                    ["cliente"] = nombreCliente,
                                    ["numeroPedido"] = orden.NumeroOrden,
                                    ["totalPedido"] = orden.Total.ToString("N2"),
                                    ["detallePedidoHtml"] = detalleCliente,
                                });
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Error enviando correo de pedido pagado al cliente");
                        }
                    });
                }

                foreach (var sub in orden.Subordenes.Where(s => s.Estado == TipoEstadoSuborden.EnPreparacion))
                {
                    var vendedor = sub.Vendedor;
                    if (vendedor == null) continue;

                    await _notificacionServicio.CrearAsync(
                        vendedor.UsuarioId,
                        TipoNotificacion.SubordenEnPreparacion,
                        "Pedido pagado — preparar envío",
                        $"El pedido {sub.NumeroSuborden} fue pagado. Puedes comenzar a prepararlo.",
                        new { subordenId = sub.SubordenId, numeroSuborden = sub.NumeroSuborden },
                        plantillaEmail: PlantillaCorreo.NuevoPedidoVendedor,
                        placeholdersEmail: new Dictionary<string, string>
                        {
                            ["vendedor"] = vendedor.NombreTienda ?? "Artesano",
                            ["numeroPedido"] = sub.NumeroSuborden,
                            ["nombreCliente"] = nombreCliente,
                            ["totalPedido"] = sub.Subtotal.ToString("N2"),
                            ["detallePedidoHtml"] = ConstruirDetallePedidoHtml(orden, nombreCliente, sub.Items, sub.Subtotal),
                        });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en NotificarVendedoresYCorreosTrasPagoAsync OrdenId={OrdenId}", ordenId);
            }
        }

        private string ConstruirDetallePedidoHtml(
            Orden orden, string nombreCliente, IEnumerable<ItemOrden> items, decimal? totalMostrar = null)
        {
            DireccionSnapshotDto? direccion = null;
            try
            {
                direccion = JsonSerializer.Deserialize<DireccionSnapshotDto>(
                    orden.DireccionEnvio,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch (JsonException)
            {
                direccion = null;
            }

            var persona = orden.Cliente?.Persona;
            var documento = persona?.NumeroDocumento ?? direccion?.DniReceptor ?? "";
            var telefono = orden.TelefonoCliente ?? persona?.Telefono ?? direccion?.Telefono ?? "";
            var pago = orden.Transacciones
                .OrderByDescending(t => t.Fecha)
                .Select(t => t.MetodoPago)
                .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m));

            TimeZoneInfo zona;
            try { zona = TimeZoneInfo.FindSystemTimeZoneById("America/Lima"); }
            catch (TimeZoneNotFoundException) { zona = TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time"); }
            var fecha = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(orden.Fecha, DateTimeKind.Utc), zona);

            string Fila(string etiqueta, string? valor)
            {
                if (string.IsNullOrWhiteSpace(valor)) return "";
                return $"<tr><td style=\"padding:6px 16px 6px 0;color:#555555;vertical-align:top;width:130px;\">{etiqueta}</td><td style=\"padding:6px 0;color:#222222;\">{WebUtility.HtmlEncode(valor)}</td></tr>";
            }

            string Bloque(string titulo, string filas) =>
                "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 14px;border:1px solid #e6e6e6;\">" +
                $"<tr><td style=\"padding:9px 12px;background:#f0f0f0;font-size:12px;font-weight:700;letter-spacing:0.08em;text-transform:uppercase;color:#222222;\">{titulo}</td></tr>" +
                $"<tr><td style=\"padding:8px 12px 12px;\"><table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"font-size:14px;\">{filas}</table></td></tr></table>";

            var html = new StringBuilder();
            html.Append(Bloque("Información",
                Fila("Finalizada:", fecha.ToString("dd/MM/yyyy HH:mm")) +
                Fila("Estado:", "Pago realizado") +
                Fila("Pago:", string.IsNullOrWhiteSpace(pago) ? "Pago confirmado" : pago)));

            html.Append(Bloque("Comprador",
                Fila("Cliente:", nombreCliente) +
                Fila("Documento:", documento) +
                Fila("E-mail:", orden.CorreoCliente) +
                Fila("Teléfono:", telefono)));

            var itemsLista = items.ToList();
            var hayPatron = itemsLista.Any(i => i.TipoProducto == TipoProducto.Patron);
            var hayFisico = itemsLista.Any(i => i.TipoProducto != TipoProducto.Patron);
            var tieneDireccion = direccion != null && !string.IsNullOrWhiteSpace(direccion.Direccion);

            var esRecojo = string.Equals(orden.ModalidadEntrega, "recojo", StringComparison.OrdinalIgnoreCase)
                || string.Equals(direccion?.ModalidadEntrega, "recojo", StringComparison.OrdinalIgnoreCase);

            if (hayFisico && esRecojo)
            {
                var punto = orden.PuntoRecojoNombre ?? direccion?.PuntoRecojoNombre;
                var dirPunto = orden.PuntoRecojoDireccion ?? direccion?.Direccion;
                var horario = orden.PuntoRecojoHorario ?? direccion?.HorarioRecojo;
                var nota = orden.HorarioRecojoNota ?? direccion?.HorarioNota;
                var digital = hayPatron
                    ? "El patrón digital va al correo y se descarga en Mis compras. "
                    : "";
                html.Append(Bloque("Recojo en punto",
                    Fila("Tipo:", digital + "Retiro en punto. Gratis.") +
                    Fila("Punto:", punto) +
                    Fila("Dirección:", dirPunto) +
                    Fila("Horario:", horario) +
                    Fila("Tu horario:", nota) +
                    Fila("A nombre de:", direccion?.NombreReceptor) +
                    Fila("Notas:", orden.Notas)));
            }
            else if (hayFisico && tieneDireccion)
            {
                var localidad = string.Join(" - ", new[] { direccion!.Distrito, direccion.Provincia, direccion.Departamento }
                    .Where(s => !string.IsNullOrWhiteSpace(s)));
                var metodo = orden.Subordenes
                    .Select(s => s.MetodoEnvio?.Nombre)
                    .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
                var tipoEnvio = hayPatron
                    ? "El patrón digital va al correo y se descarga en Mis compras. El resto se envía a domicilio."
                    : (string.IsNullOrWhiteSpace(metodo) ? "Envío a domicilio." : metodo);
                html.Append(Bloque("Envío a domicilio",
                    Fila("Método:", tipoEnvio) +
                    Fila("Costo:", "Se paga en la agencia al recoger.") +
                    Fila("A nombre de:", direccion.NombreReceptor) +
                    Fila("Documento:", direccion.DniReceptor) +
                    Fila("Localidad:", localidad) +
                    Fila("Dirección:", direccion.Direccion) +
                    Fila("Obs.:", direccion.Referencia) +
                    Fila("Notas:", orden.Notas)));
            }
            else if (!hayFisico)
            {
                html.Append(Bloque("Entrega",
                    Fila("Tipo:", "Patrón digital. El PDF se entrega por correo y también queda en Mis compras.")));
            }

            html.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 4px;border:1px solid #e6e6e6;\">");
            html.Append("<tr><td colspan=\"3\" style=\"padding:9px 12px;background:#f0f0f0;font-size:12px;font-weight:700;letter-spacing:0.08em;text-transform:uppercase;color:#222222;\">Artículos</td></tr>");
            foreach (var item in itemsLista)
            {
                var variante = string.IsNullOrWhiteSpace(item.NombreVariante)
                    ? ""
                    : $" · {WebUtility.HtmlEncode(item.NombreVariante)}";
                var urlImg = IdentificadorMedia.UrlEntregaImagen(item.ImagenUrl, _urlPublicaMedia);
                html.Append("<tr>");
                html.Append("<td style=\"padding:12px 8px 12px 12px;border-top:1px solid #eeeeee;width:72px;vertical-align:top;\">");
                if (urlImg != null)
                {
                    html.Append("<img src=\"").Append(WebUtility.HtmlEncode(urlImg)).Append("\" width=\"64\" height=\"64\" alt=\"")
                        .Append(WebUtility.HtmlEncode(item.NombreProducto))
                        .Append("\" style=\"display:block;width:64px;height:64px;object-fit:cover;background:#f6f6f6;border:1px solid #eeeeee;\" />");
                }
                else
                {
                    html.Append("<div style=\"width:64px;height:64px;background:#f6f6f6;border:1px solid #eeeeee;\"></div>");
                }
                html.Append("</td>");
                html.Append("<td style=\"padding:12px 8px 12px 0;border-top:1px solid #eeeeee;vertical-align:top;\">")
                    .Append(WebUtility.HtmlEncode(item.NombreProducto)).Append(variante)
                    .Append("<br><span style=\"color:#777777;\">").Append(item.Cantidad).Append(" uni.</span>");
                if (item.TipoProducto == TipoProducto.Patron)
                {
                    var urlPdf = IdentificadorMedia.UrlEntregaArchivo(item.ArchivoPatronUrl, _urlPublicaMedia);
                    if (urlPdf != null)
                    {
                        html.Append("<br><a href=\"").Append(WebUtility.HtmlEncode(urlPdf))
                            .Append("\" style=\"display:inline-block;margin-top:8px;padding:8px 14px;background:#222222;color:#ffffff;text-decoration:none;font-size:12px;font-weight:700;letter-spacing:0.04em;\">Descargar PDF</a>");
                    }
                }
                html.Append("</td>");
                html.Append("<td style=\"padding:12px 12px 12px 0;border-top:1px solid #eeeeee;text-align:right;white-space:nowrap;vertical-align:top;font-weight:600;\">S/ ")
                    .Append(item.TotalLinea.ToString("N2")).Append("</td></tr>");
            }
            html.Append("<tr><td colspan=\"2\" style=\"padding:14px 8px 14px 12px;border-top:1px solid #e6e6e6;text-align:right;font-weight:700;\">Importe total</td>")
                .Append("<td style=\"padding:14px 12px 14px 0;border-top:1px solid #e6e6e6;text-align:right;font-weight:700;white-space:nowrap;\">S/ ")
                .Append((totalMostrar ?? orden.Total).ToString("N2")).Append("</td></tr></table>");
            return html.ToString();
        }

        private async Task<ResultadoOperacion<ResultadoProcesarPagoOrdenDto>> AplicarConsultaYMapearAsync(
            Transaccion transaccion,
            EstadoPagoDto estado,
            string paymentMethodIdFallback)
        {
            // Timeout/5xx al consultar ≠ rechazo. No tocar transacción/orden.
            if (estado.ConsultaFallida)
            {
                return ResultadoOperacion<ResultadoProcesarPagoOrdenDto>.SetError(
                    "No pudimos verificar el estado de tu pago en este momento. Intenta de nuevo en unos segundos.");
            }

            var aplicado = await AplicarResultadoProveedorAsync(new ResultadoPagoVerificadoDto
            {
                TransaccionId = transaccion.TransaccionId,
                IdPagoExterno = estado.IdPagoExterno ?? transaccion.TransaccionProveedorId ?? string.Empty,
                Exitoso = estado.Exitoso,
                Pendiente = estado.Pendiente,
                MontoConfirmado = estado.MontoConfirmado ?? transaccion.Monto,
                MetodoPago = estado.MetodoPago ?? paymentMethodIdFallback,
                Moneda = estado.Moneda,
                EstadoExterno = estado.EstadoExterno,
                StatusDetail = estado.StatusDetail,
                RespuestaCruda = estado.RespuestaCruda,
            });

            if (!aplicado.Exito || aplicado.Datos == null)
                return ResultadoOperacion<ResultadoProcesarPagoOrdenDto>.SetError(
                    aplicado.Mensaje ?? "No se pudo consultar el estado del pago.");

            await _context.Entry(transaccion).ReloadAsync();
            var msg = estado.Exitoso
                ? "Pago acreditado correctamente."
                : estado.Pendiente
                    ? "Pago en proceso de confirmación."
                    : MensajesRechazoMercadoPago.ParaUsuario(
                        estado.StatusDetail,
                        estado.MetodoPago ?? paymentMethodIdFallback);

            if (estado.Exitoso || estado.Pendiente)
            {
                return ResultadoOperacion<ResultadoProcesarPagoOrdenDto>.SetExito(
                    MapearProcesar(transaccion, estado.Exitoso, estado.Pendiente, estado.StatusDetail, msg));
            }

            return new ResultadoOperacion<ResultadoProcesarPagoOrdenDto>
            {
                Exito = false,
                Mensaje = msg,
                Datos = MapearProcesar(transaccion, false, false, estado.StatusDetail, msg),
            };
        }

        private string? ObtenerNotificationUrlMercadoPago(string codigoProveedor)
        {
            if (!string.Equals(codigoProveedor, CodigoProveedorPago.MercadoPago, StringComparison.OrdinalIgnoreCase))
                return null;

            var baseUrl = (_mercadoPago.UrlBase ?? string.Empty).Trim().TrimEnd('/');
            if (string.IsNullOrWhiteSpace(baseUrl))
                return null;

            // En local MP no puede llamar al webhook; omitir evita errores en create.
            if (baseUrl.Contains("localhost", StringComparison.OrdinalIgnoreCase) ||
                baseUrl.Contains("127.0.0.1", StringComparison.OrdinalIgnoreCase))
                return null;

            return $"{baseUrl}/api/pagos/mercadopago/webhook";
        }

        private async Task<(string? TituloCliente, string? CuerpoCliente, List<(Guid, string, string)> NotifsVendedor)>
            ActivarOrdenTrasPagoAsync(Guid ordenId)
        {
            var orden = await _context.Ordenes
                .Include(o => o.Subordenes)
                    .ThenInclude(s => s.Vendedor)
                .Include(o => o.Subordenes)
                    .ThenInclude(s => s.Items)
                        .ThenInclude(i => i.Variante!)
                            .ThenInclude(v => v.Stock)
                .FirstAsync(o => o.OrdenId == ordenId);

            if (orden.Estado != TipoEstadoOrden.PendientePago)
                return (null, null, new List<(Guid, string, string)>());

            orden.Estado = TipoEstadoOrden.Pagada;
            HistorialPedido.RegistrarOrden(
                _context, orden, TipoEstadoOrden.Pagada, "Pago confirmado",
                $"S/ {orden.Total:N2}", ActoresHistorial.Pasarela);

            // La venta se concreta: las unidades reservadas dejan de estar "en espera".
            // (cantidad_disponible ya se descontó al reservar; aquí solo se libera la reserva.)
            foreach (var item in orden.Subordenes.SelectMany(s => s.Items))
            {
                if (item.TipoProducto == TipoProducto.Patron || item.Variante?.Stock == null) continue;
                item.Variante.Stock.CantidadReservada =
                    Math.Max(0, item.Variante.Stock.CantidadReservada - item.Cantidad);
            }

            var notifsVendedor = new List<(Guid, string, string)>();
            foreach (var sub in orden.Subordenes.Where(s => s.Estado == TipoEstadoSuborden.Pendiente))
            {
                sub.Estado = TipoEstadoSuborden.EnPreparacion;
                HistorialPedido.RegistrarSuborden(
                    _context, sub, TipoEstadoSuborden.EnPreparacion, "Tienda preparando el pedido",
                    $"{sub.Vendedor.NombreTienda} ({sub.NumeroSuborden})", ActoresHistorial.Sistema);
                notifsVendedor.Add((
                    sub.Vendedor.UsuarioId,
                    "Pedido pagado — preparar envío",
                    $"El pedido {sub.NumeroSuborden} fue pagado. Puedes comenzar a prepararlo."));
            }

            return (
                "¡Pago confirmado!",
                $"Tu pedido {orden.NumeroOrden} fue pagado correctamente. Los artesanos comenzarán a prepararlo.",
                notifsVendedor);
        }

        private static ResultadoProcesarPagoOrdenDto MapearProcesar(
            Transaccion t,
            bool pagado,
            bool pendiente = false,
            string? statusDetail = null,
            string? mensaje = null) =>
            new()
            {
                TransaccionId = t.TransaccionId,
                OrdenId = t.OrdenId,
                Proveedor = t.Proveedor,
                TransaccionProveedorId = t.TransaccionProveedorId,
                Estado = new EnumeracionDto
                {
                    Id = (int)t.Estado,
                    Nombre = t.Estado.GetDescription(),
                },
                Monto = t.Monto,
                MetodoPago = t.MetodoPago,
                EstadoExterno = statusDetail,
                StatusDetail = statusDetail,
                MensajeUsuario = mensaje,
                Pagado = pagado,
                Pendiente = pendiente,
            };

        private static ResultadoProcesarPagoOrdenDto MapearProcesarDesdeOrdenDto(
            TransaccionOrdenDto t,
            ResultadoPagoDto r,
            bool pagado) =>
            new()
            {
                TransaccionId = t.TransaccionId,
                OrdenId = t.OrdenId,
                Proveedor = t.Proveedor,
                TransaccionProveedorId = t.TransaccionProveedorId,
                Estado = t.Estado,
                Monto = t.Monto,
                MetodoPago = t.MetodoPago,
                EstadoExterno = r.EstadoExterno,
                StatusDetail = r.StatusDetail,
                MensajeUsuario = pagado ? "Pago acreditado correctamente." : null,
                Pagado = pagado,
                Pendiente = false,
            };
    }

    internal static class TransaccionOrdenMapping
    {
        public static TransaccionOrdenDto ToOrdenDto(this Transaccion entidad) =>
            new()
            {
                TransaccionId = entidad.TransaccionId,
                OrdenId = entidad.OrdenId,
                Proveedor = entidad.Proveedor,
                TransaccionProveedorId = entidad.TransaccionProveedorId,
                Tipo = new EnumeracionDto
                {
                    Id = (int)entidad.Tipo,
                    Nombre = entidad.Tipo.GetDescription(),
                },
                Monto = entidad.Monto,
                Estado = new EnumeracionDto
                {
                    Id = (int)entidad.Estado,
                    Nombre = entidad.Estado.GetDescription(),
                },
                MetodoPago = entidad.MetodoPago,
                Fecha = entidad.Fecha,
            };
    }
}
