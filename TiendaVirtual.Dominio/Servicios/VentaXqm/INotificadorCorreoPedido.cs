using System;
using TiendaVirtual.Comun.Enumeracion;

namespace TiendaVirtual.Dominio.Servicios.VentaXqm
{
    /// <summary>
    /// Encola un correo de pedido al cliente. No lanza; ignora reenvíos de la misma plantilla
    /// para el mismo pedido (y la misma tienda cuando se indica <c>subordenId</c>).
    /// </summary>
    public interface INotificadorCorreoPedido
    {
        void Encolar(Guid ordenId, PlantillaCorreo plantilla, string? motivo = null, Guid? subordenId = null);
    }
}
