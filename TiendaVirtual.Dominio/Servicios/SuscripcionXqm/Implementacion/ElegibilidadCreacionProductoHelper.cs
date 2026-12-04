using Microsoft.EntityFrameworkCore;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Modelo.VendedorXqm;
using TiendaVirtual.Intercambio.Dto.VendedorXqm;

namespace TiendaVirtual.Dominio.Servicios.SuscripcionXqm.Implementacion
{
    /// <summary>
    /// Misma regla para que un vendedor cree un producto y para que el
    /// administrador lo cree a nombre de una tienda: cuenta verificada,
    /// plan vigente y cupo del plan (los pausados no ocupan espacio).
    /// </summary>
    internal static class ElegibilidadCreacionProductoHelper
    {
        public static async Task<ElegibilidadCreacionProductoDto?> EvaluarAsync(
            TiendaVirtualDbContext context, int vendedorId, bool mensajeAdmin = false)
        {
            var vendedor = await context.Vendedores.AsNoTracking()
                .FirstOrDefaultAsync(v => v.VendedorId == vendedorId);
            if (vendedor == null) return null;
            return await EvaluarAsync(context, vendedor, mensajeAdmin);
        }

        public static async Task<ElegibilidadCreacionProductoDto> EvaluarAsync(
            TiendaVirtualDbContext context, Vendedor vendedor, bool mensajeAdmin = false)
        {
            var cuentaVerificada = vendedor.Estado == TipoEstadoVendedor.Activo;
            if (!cuentaVerificada)
            {
                return new ElegibilidadCreacionProductoDto
                {
                    CuentaVerificada = false,
                    PlanActivo = false,
                    PuedeCrearProducto = false,
                    CodigoBloqueo = "VERIFICACION",
                    Mensaje = MensajeVerificacion(vendedor.Estado, mensajeAdmin),
                };
            }

            var plan = await LimiteProductosPlanHelper.ObtenerPlanVigenteAsync(
                context, vendedor.VendedorId, DateTime.UtcNow);
            var enUso = await LimiteProductosPlanHelper.ContarEnUsoAsync(
                context, vendedor.VendedorId);

            var dto = new ElegibilidadCreacionProductoDto
            {
                CuentaVerificada = true,
                PlanActivo = plan != null,
                NombrePlan = plan?.Nombre,
                MaxProductos = plan?.MaxProductos,
                ProductosEnUso = enUso,
            };

            if (plan == null)
            {
                dto.PuedeCrearProducto = false;
                dto.CodigoBloqueo = "PLAN";
                dto.Mensaje = mensajeAdmin
                    ? "Esta tienda no tiene un plan activo. Debe contratar o reactivar su suscripción antes de crear productos."
                    : "Necesitas un plan activo para crear productos. Contrata o reactiva tu suscripción en la sección de planes.";
                return dto;
            }

            if (plan.MaxProductos is int max && enUso >= max)
            {
                dto.PuedeCrearProducto = false;
                dto.CodigoBloqueo = "LIMITE_PLAN";
                dto.Mensaje = mensajeAdmin
                    ? $"Esta tienda alcanzó el máximo de {plan.MaxProductos} productos de su plan {plan.Nombre}. Pausa un producto para liberar espacio o asígnale un plan superior."
                    : LimiteProductosPlanHelper.MensajeLimiteAlcanzado(plan);
                return dto;
            }

            dto.PuedeCrearProducto = true;
            dto.CodigoBloqueo = "OK";
            dto.Mensaje = mensajeAdmin
                ? "Puedes crear un producto para esta tienda."
                : "Puedes crear productos.";
            return dto;
        }

        private static string MensajeVerificacion(TipoEstadoVendedor estado, bool admin) =>
            admin
                ? estado switch
                {
                    TipoEstadoVendedor.PendienteVerificacion =>
                        "Esta tienda aún no está verificada. El vendedor debe completar su verificación antes de crear productos.",
                    TipoEstadoVendedor.Rechazado =>
                        "La verificación de esta tienda fue rechazada. No se pueden crear productos hasta que se apruebe.",
                    TipoEstadoVendedor.Suspendido =>
                        "Esta tienda está suspendida. Reactívala antes de crear productos.",
                    _ => "Esta tienda no está habilitada para crear productos.",
                }
                : estado switch
                {
                    TipoEstadoVendedor.PendienteVerificacion =>
                        "Tu cuenta de vendedor aún no está verificada. Envía tus documentos primero.",
                    TipoEstadoVendedor.Rechazado =>
                        "Tu verificación fue rechazada. Revisa el detalle y reenvía tus documentos.",
                    TipoEstadoVendedor.Suspendido =>
                        "Tu cuenta de vendedor está suspendida. Contacta al soporte.",
                    _ => "Tu cuenta de vendedor no está habilitada para crear productos.",
                };
    }
}
