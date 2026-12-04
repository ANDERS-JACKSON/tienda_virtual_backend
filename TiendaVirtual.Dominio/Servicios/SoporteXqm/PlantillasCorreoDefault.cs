using TiendaVirtual.Comun.Enumeracion;

namespace TiendaVirtual.Dominio.Servicios.SoporteXqm
{
    /// <summary>
    /// Plantillas HTML de respaldo. El diseño es el mismo para todos los correos:
    /// hoja blanca, marca centrada y el detalle del mensaje debajo.
    /// </summary>
    public static class PlantillasCorreoDefault
    {
        public const string MarcaDiseno = "data-correo=\"tienda\"";

        private const string EstiloBase = @"
<!DOCTYPE html>
<html lang=""es"">
  <body style=""margin:0;padding:0;background:#e6e6e6;font-family:Montserrat,Segoe UI,Helvetica,Arial,sans-serif;color:#222222;"">
    <table role=""presentation"" width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""padding:28px 12px;background:#e6e6e6;"">
      <tr><td align=""center"">
        <table role=""presentation"" width=""640"" cellpadding=""0"" cellspacing=""0"" data-correo=""tienda"" style=""max-width:640px;width:100%;background:#ffffff;border:1px solid #e6e6e6;"">
          <tr><td style=""padding:36px 40px 8px;text-align:center;"">
            <p style=""margin:0;font-size:22px;font-weight:800;letter-spacing:0.14em;text-transform:uppercase;"">Artesanías Perú</p>
          </td></tr>
          <tr><td style=""padding:18px 40px 36px;font-size:14px;line-height:1.6;color:#333333;"">
            {CONTENIDO}
          </td></tr>
          <tr><td style=""padding:16px 40px 28px;text-align:center;font-size:12px;color:#777777;"">
            Artesanías Perú
          </td></tr>
        </table>
      </td></tr>
    </table>
  </body>
</html>";

        public static string Envolver(string contenido) =>
            EstiloBase.Replace("{CONTENIDO}", contenido.Trim(), StringComparison.Ordinal);

        public static (string asunto, string cuerpo) Obtener(PlantillaCorreo plantilla) => plantilla switch
        {
            PlantillaCorreo.CreacionUsuario => (
                "Te hemos creado una cuenta",
                Envolver(@"
            <p style=""margin:0 0 18px;text-align:center;"">Te hemos creado una cuenta en nuestra tienda.</p>
            <p style=""margin:0 0 8px;text-align:center;"">Estos son los datos de acceso:</p>
            <p style=""margin:0;text-align:center;"">Correo: <strong>{usuario}</strong></p>
            <p style=""margin:4px 0 18px;text-align:center;"">Contraseña: <strong>{clave}</strong></p>
            <p style=""margin:0;text-align:center;font-size:13px;color:#555555;"">Esta contraseña fue generada automáticamente. Puedes cambiarla cuando entres.</p>")),

            PlantillaCorreo.RecuperacionClave => (
                "Tu nueva contraseña",
                Envolver(@"
            <p style=""margin:0 0 18px;text-align:center;"">Recibimos tu solicitud para restablecer la contraseña.</p>
            <p style=""margin:0;text-align:center;"">Correo: <strong>{usuario}</strong></p>
            <p style=""margin:4px 0 18px;text-align:center;"">Nueva contraseña: <strong>{clave}</strong></p>
            <p style=""margin:0;text-align:center;font-size:13px;color:#555555;"">Al entrar te pediremos cambiarla.</p>")),

            PlantillaCorreo.NuevoPedidoVendedor => (
                "Nuevo pedido pagado {numeroPedido}",
                Envolver(@"
            <p style=""margin:0 0 16px;text-align:center;"">Hola <strong>{vendedor}</strong>, tienes un pedido pagado en tu tienda.</p>
            <p style=""margin:0 0 16px;text-align:center;background:#efefef;padding:10px 12px;font-weight:700;letter-spacing:0.06em;"">PEDIDO {numeroPedido}</p>
            <p style=""margin:0 0 8px;"">Cliente: <strong>{nombreCliente}</strong></p>
            <p style=""margin:0 0 16px;"">Total: <strong>S/ {totalPedido}</strong></p>
            {detallePedidoHtml}
            <p style=""margin:18px 0 0;text-align:center;font-size:13px;color:#555555;"">El pago ya está confirmado. Puedes preparar el envío.</p>")),

            PlantillaCorreo.PedidoPagadoCliente => (
                "Detalle pedido {numeroPedido}",
                Envolver(@"
            <p style=""margin:0 0 12px;text-align:center;""><strong>{cliente}</strong>, tu pago se confirmó con éxito.</p>
            <p style=""margin:0 0 18px;text-align:center;"">Las tiendas empezarán a preparar tu pedido y te avisaremos cuando avance.</p>
            <p style=""margin:0 0 22px;text-align:center;font-weight:700;"">¡Gracias por tu compra!</p>
            <p style=""margin:0 0 18px;text-align:center;background:#efefef;padding:10px 12px;font-weight:700;letter-spacing:0.08em;text-transform:uppercase;"">Pedido {numeroPedido} · pagado</p>
            {lineaTiempoHtml}
            {datosEnvioHtml}
            {detallePedidoHtml}
            {botonPedidoHtml}")),

            PlantillaCorreo.PedidoEnviadoCliente => (
                "Tu pedido {numeroPedido} va en camino",
                Envolver(@"
            <p style=""margin:0 0 12px;text-align:center;""><strong>{cliente}</strong>, tu pedido ya va en camino.</p>
            <p style=""margin:0 0 18px;text-align:center;"">La tienda <strong>{nombreTienda}</strong> lo envió. Usa los datos de abajo para recogerlo en la agencia o seguir el envío.</p>
            <p style=""margin:0 0 22px;text-align:center;font-weight:700;"">¡Gracias por tu compra!</p>
            <p style=""margin:0 0 18px;text-align:center;background:#efefef;padding:10px 12px;font-weight:700;letter-spacing:0.08em;text-transform:uppercase;"">Pedido {numeroPedido} · enviado</p>
            {lineaTiempoHtml}
            {datosEnvioHtml}
            {detallePedidoHtml}
            {botonPedidoHtml}")),

            PlantillaCorreo.VerificacionResultado => (
                "{titulo}",
                Envolver(@"
            <p style=""margin:0 0 14px;text-align:center;"">Hola <strong>{vendedor}</strong>.</p>
            <p style=""margin:0 0 8px;text-align:center;font-weight:700;"">{titulo}</p>
            <p style=""margin:0;text-align:center;"">{mensaje}</p>
            <p style=""margin:16px 0 0;text-align:center;"">Resultado: <strong>{resultado}</strong></p>")),

            PlantillaCorreo.NuevoMensajeContacto => (
                "Nuevo mensaje de contacto",
                Envolver(@"
            <p style=""margin:0 0 12px;text-align:center;"">Llegó un mensaje desde la tienda.</p>
            <p style=""margin:0;"">{mensaje}</p>")),

            PlantillaCorreo.SuscripcionPagada => (
                "Pago confirmado: plan {plan}",
                Envolver(@"
            <p style=""margin:0 0 12px;text-align:center;"">Hola <strong>{vendedor}</strong>, recibimos tu pago.</p>
            <p style=""margin:0 0 18px;text-align:center;"">Tu plan <strong>{plan}</strong> está activo.</p>
            <p style=""margin:0 0 18px;text-align:center;background:#efefef;padding:10px 12px;font-weight:700;letter-spacing:0.08em;"">PLAN {plan}</p>
            <p style=""margin:0 0 6px;"">Concepto: <strong>{concepto}</strong></p>
            <p style=""margin:0 0 6px;"">Monto pagado: <strong>{monto}</strong></p>
            <p style=""margin:0 0 6px;"">Fecha de pago: <strong>{fechaPago}</strong></p>
            <p style=""margin:0 0 18px;"">Vigente hasta: <strong>{vigenteHasta}</strong></p>
            <p style=""margin:0;text-align:center;font-size:13px;color:#555555;"">Gracias por vender con nosotros.</p>")),

            PlantillaCorreo.SuscripcionPorVencer => (
                "Tu plan {plan} vence el {venceEl}",
                Envolver(@"
            <p style=""margin:0 0 12px;text-align:center;"">Hola <strong>{vendedor}</strong>.</p>
            <p style=""margin:0 0 18px;text-align:center;"">{detalle}</p>
            <p style=""margin:0 0 18px;text-align:center;background:#efefef;padding:10px 12px;font-weight:700;letter-spacing:0.08em;"">VENCE EL {venceEl}</p>
            <p style=""margin:0 0 6px;"">Plan: <strong>{plan}</strong></p>
            <p style=""margin:0 0 18px;"">Monto de renovación: <strong>{monto}</strong></p>
            <p style=""margin:0;text-align:center;font-size:13px;color:#555555;"">Ya puedes renovar desde <strong>Mi suscripción</strong> en tu panel. El tiempo pagado se suma a tu fecha actual.</p>")),

            PlantillaCorreo.PedidoEntregadoCliente => (
                "Tu pedido {numeroPedido} fue entregado",
                Envolver(@"
            <p style=""margin:0 0 12px;text-align:center;""><strong>{cliente}</strong>, tu pedido fue entregado.</p>
            <p style=""margin:0 0 18px;text-align:center;"">La tienda <strong>{nombreTienda}</strong> confirmó la entrega. Si algo no coincide, responde este correo.</p>
            <p style=""margin:0 0 22px;text-align:center;font-weight:700;"">¡Gracias por tu compra!</p>
            <p style=""margin:0 0 18px;text-align:center;background:#efefef;padding:10px 12px;font-weight:700;letter-spacing:0.08em;text-transform:uppercase;"">Pedido {numeroPedido} · entregado</p>
            {lineaTiempoHtml}
            {datosEnvioHtml}
            {detallePedidoHtml}
            {botonPedidoHtml}")),

            PlantillaCorreo.ActivarCuenta => (
                "Debes activar tu cuenta",
                Envolver(@"
            <p style=""margin:0 0 12px;text-align:center;""><strong>{nombre}</strong>, te has registrado con éxito.</p>
            <p style=""margin:0 0 18px;text-align:center;"">Sólo falta que actives tu cuenta para poder ingresar.</p>
            <p style=""margin:0 0 18px;text-align:center;""><a href=""{enlaceHtml}"" style=""display:inline-block;background:#111111;color:#ffffff;padding:12px 22px;text-decoration:none;font-weight:700;letter-spacing:0.08em;"">ACTIVAR CUENTA</a></p>
            <p style=""margin:0;text-align:center;font-size:13px;color:#555555;"">El enlace vence en 48 horas. Si no fuiste tú, ignora este correo.</p>")),

            PlantillaCorreo.BienvenidaCuenta => (
                "Tu cuenta fue creada",
                Envolver(@"
            <p style=""margin:0 0 12px;text-align:center;""><strong>{nombre}</strong>, ¡bienvenido(a) a Artesanías Perú!</p>
            <p style=""margin:0 0 8px;text-align:center;"">Tu cuenta fue creada y ya está activa.</p>
            <p style=""margin:0 0 18px;text-align:center;"">Correo: <strong>{usuario}</strong></p>
            <p style=""margin:0 0 18px;text-align:center;""><a href=""{enlaceHtml}"" style=""display:inline-block;background:#111111;color:#ffffff;padding:12px 22px;text-decoration:none;font-weight:700;letter-spacing:0.08em;"">IR A LA TIENDA</a></p>
            <p style=""margin:0 0 6px;text-align:center;font-size:13px;color:#555555;"">Ingresas con el botón <strong>Continuar con Google</strong>, sin contraseña.</p>
            <p style=""margin:0;text-align:center;font-size:13px;color:#555555;"">Si no fuiste tú, responde a este correo o escríbenos por la página de contacto.</p>")),

            PlantillaCorreo.PedidoListoRecogerCliente => (
                "Tu pedido {numeroPedido} está listo para recoger",
                Envolver(@"
            <p style=""margin:0 0 12px;text-align:center;""><strong>{cliente}</strong>, tu pedido está listo para recoger.</p>
            <p style=""margin:0 0 18px;text-align:center;"">La tienda <strong>{nombreTienda}</strong> lo dejó en <strong>{punto}</strong>. Acércate dentro del horario de atención con tu documento de identidad.</p>
            <p style=""margin:0 0 22px;text-align:center;font-weight:700;"">¡Te esperamos!</p>
            <p style=""margin:0 0 18px;text-align:center;background:#efefef;padding:10px 12px;font-weight:700;letter-spacing:0.08em;text-transform:uppercase;"">Pedido {numeroPedido} · listo para recoger</p>
            {lineaTiempoHtml}
            {datosEnvioHtml}
            {detallePedidoHtml}
            {botonPedidoHtml}")),

            PlantillaCorreo.PedidoRecibidoCliente => (
                "Hemos recibido tu pedido {numeroPedido}",
                Envolver(@"
            <p style=""margin:0 0 12px;text-align:center;""><strong>{cliente}</strong>, recibimos tu pedido.</p>
            <p style=""margin:0 0 18px;text-align:center;"">Lo registramos y te avisaremos cuando se confirme el pago.</p>
            <p style=""margin:0 0 18px;text-align:center;background:#efefef;padding:10px 12px;font-weight:700;letter-spacing:0.08em;"">PEDIDO {numeroPedido}</p>
            <p style=""margin:0 0 8px;text-align:center;"">Total: <strong>S/ {totalPedido}</strong></p>
            <p style=""margin:18px 0 0;text-align:center;font-size:13px;color:#555555;"">Puedes seguir el estado con el correo de esta compra.</p>")),

            PlantillaCorreo.PedidoEnPreparacionCliente => (
                "Tu pedido {numeroPedido} está en preparación",
                Envolver(@"
            <p style=""margin:0 0 12px;text-align:center;""><strong>{cliente}</strong>, tu pedido ya se está preparando.</p>
            <p style=""margin:0 0 18px;text-align:center;"">La tienda <strong>{nombreTienda}</strong> empezó a alistar tus productos. Te avisaremos cuando salga.</p>
            <p style=""margin:0 0 18px;text-align:center;background:#efefef;padding:10px 12px;font-weight:700;letter-spacing:0.08em;text-transform:uppercase;"">Pedido {numeroPedido} · en preparación</p>
            {lineaTiempoHtml}
            {datosEnvioHtml}
            {detallePedidoHtml}
            {botonPedidoHtml}")),

            PlantillaCorreo.PedidoCanceladoCliente => (
                "Tu pedido {numeroPedido} fue cancelado",
                Envolver(@"
            <p style=""margin:0 0 12px;text-align:center;""><strong>{cliente}</strong>, tu pedido fue cancelado.</p>
            <p style=""margin:0 0 14px;text-align:center;"">Motivo: <strong>{motivo}</strong></p>
            <p style=""margin:0 0 22px;text-align:center;font-size:13px;color:#555555;"">Si ya pagaste, el reembolso se gestiona por separado. Si tienes dudas, responde este correo.</p>
            <p style=""margin:0 0 18px;text-align:center;background:#efefef;padding:10px 12px;font-weight:700;letter-spacing:0.08em;text-transform:uppercase;"">Pedido {numeroPedido} · cancelado</p>
            {lineaTiempoHtml}
            {datosEnvioHtml}
            {detallePedidoHtml}
            {botonPedidoHtml}")),

            _ => (
                "Notificación",
                Envolver("<p style=\"margin:0;text-align:center;\">Tienes una nueva notificación.</p>"))
        };
    }
}
