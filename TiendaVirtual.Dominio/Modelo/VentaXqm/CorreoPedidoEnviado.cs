using TiendaVirtual.Comun.Enumeracion;

namespace TiendaVirtual.Dominio.Modelo.VentaXqm
{
    /// <summary>
    /// Idempotencia de correos de pedido al cliente (un envío por orden, plantilla y tienda).
    /// </summary>
    public class CorreoPedidoEnviado
    {
        public Guid OrdenId { get; set; }
        public PlantillaCorreo Plantilla { get; set; }
        /// <summary>Guid.Empty cuando el correo es de toda la orden.</summary>
        public Guid SubordenId { get; set; }
        public DateTime EnviadoEn { get; set; }

        public virtual Orden Orden { get; set; } = null!;
    }
}
