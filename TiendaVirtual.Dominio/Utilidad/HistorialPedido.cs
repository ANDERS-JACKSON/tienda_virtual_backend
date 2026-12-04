using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Modelo.VentaXqm;

namespace TiendaVirtual.Dominio.Utilidad
{
    /// <summary>
    /// Línea de tiempo del pedido y estado agregado de la orden (multitienda).
    /// Los métodos solo agregan entidades al contexto: el llamador hace SaveChanges
    /// dentro de su transacción, así el hito y el cambio de estado son atómicos.
    /// </summary>
    public static class HistorialPedido
    {
        public static void Registrar(
            TiendaVirtualDbContext context,
            Guid ordenId,
            Guid? subordenId,
            string estado,
            string titulo,
            string? detalle,
            string actor,
            Guid? usuarioId = null,
            DateTime? fecha = null)
        {
            context.OrdenesHistorial.Add(new OrdenHistorial
            {
                OrdenId = ordenId,
                SubordenId = subordenId,
                Estado = Recortar(estado, 30)!,
                Titulo = Recortar(titulo, 150)!,
                Detalle = Recortar(detalle, 500),
                Actor = actor,
                UsuarioId = usuarioId,
                Fecha = fecha ?? DateTime.UtcNow,
            });
        }

        public static void RegistrarOrden(
            TiendaVirtualDbContext context, Orden orden, TipoEstadoOrden estado,
            string titulo, string? detalle, string actor, Guid? usuarioId = null)
            => Registrar(context, orden.OrdenId, null, estado.GetDescription(), titulo, detalle, actor, usuarioId);

        public static void RegistrarSuborden(
            TiendaVirtualDbContext context, Suborden suborden, TipoEstadoSuborden estado,
            string titulo, string? detalle, string actor, Guid? usuarioId = null)
            => Registrar(context, suborden.OrdenId, suborden.SubordenId, estado.GetDescription(),
                titulo, detalle, actor, usuarioId);

        /// <summary>
        /// Calcula el estado de la orden a partir de sus subórdenes (requiere
        /// <c>orden.Subordenes</c> cargadas). Solo mueve órdenes ya pagadas y en curso;
        /// nunca toca pendientes de pago, canceladas ni disputadas.
        /// Devuelve true si cambió (y deja el hito en el historial).
        /// </summary>
        public static bool RecalcularEstadoOrden(TiendaVirtualDbContext context, Orden orden, Guid? usuarioId = null)
        {
            if (orden.Estado is not (TipoEstadoOrden.Pagada or TipoEstadoOrden.EnPreparacion or TipoEstadoOrden.EnCamino))
                return false;

            var activas = orden.Subordenes.Where(s => s.Estado != TipoEstadoSuborden.Cancelada).ToList();
            TipoEstadoOrden nuevo;
            if (activas.Count == 0)
                nuevo = TipoEstadoOrden.Cancelada;
            else if (activas.Any(s => s.Estado == TipoEstadoSuborden.EnDisputa))
                nuevo = TipoEstadoOrden.Disputada;
            else if (activas.All(s => s.Estado == TipoEstadoSuborden.Entregada))
                nuevo = TipoEstadoOrden.Entregada;
            else if (activas.All(s => s.Estado is TipoEstadoSuborden.EnCamino or TipoEstadoSuborden.Entregada))
                nuevo = TipoEstadoOrden.EnCamino;
            else if (activas.Any(s => s.Estado is TipoEstadoSuborden.EnPreparacion or TipoEstadoSuborden.EnCamino or TipoEstadoSuborden.Entregada))
                nuevo = TipoEstadoOrden.EnPreparacion;
            else
                nuevo = orden.Estado;

            if (nuevo == orden.Estado) return false;

            orden.Estado = nuevo;
            var (titulo, detalle) = nuevo switch
            {
                TipoEstadoOrden.Entregada => ("Pedido entregado", "Todas las tiendas entregaron su parte del pedido."),
                TipoEstadoOrden.EnCamino => (orden.ModalidadEntrega == "recojo" ? "Pedido listo para recoger" : "Pedido en camino",
                    "Todas las tiendas despacharon su parte del pedido."),
                TipoEstadoOrden.EnPreparacion when activas.Any(s => s.Estado is TipoEstadoSuborden.EnCamino or TipoEstadoSuborden.Entregada) =>
                    ("Pedido parcialmente despachado", "Una o más tiendas ya despacharon; las demás siguen preparando."),
                TipoEstadoOrden.EnPreparacion => ("Pedido en preparación", "Una o más tiendas ya están preparando el pedido."),
                TipoEstadoOrden.Disputada => ("Pedido en disputa", null),
                TipoEstadoOrden.Cancelada => ("Pedido cancelado", "Todas las partes del pedido fueron canceladas."),
                _ => (nuevo.GetDescription(), (string?)null),
            };
            RegistrarOrden(context, orden, nuevo, titulo, detalle, ActoresHistorial.Sistema, usuarioId);
            return true;
        }

        private static string? Recortar(string? valor, int max)
        {
            if (string.IsNullOrWhiteSpace(valor)) return null;
            var v = valor.Trim();
            return v.Length <= max ? v : v[..max];
        }
    }
}
