using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TiendaVirtual.Intercambio.Dto.Sistema;

namespace TiendaVirtual.Intercambio.Dto.VendedorXqm
{
    public class PedidoVendedorDto
    {
        public Guid SubordenId { get; set; }
        public string NumeroSuborden { get; set; } = null!;
        public string NombreCliente { get; set; } = null!;
        public string CorreoCliente { get; set; } = null!;
        public decimal Subtotal { get; set; }
        public decimal MontoEnvio { get; set; }
        public decimal MontoVendedor { get; set; }
        public EnumeracionDto Estado { get; set; } = null!;
        /// <summary>El cliente ya pagó la orden (la tienda puede empezar a prepararla).</summary>
        public bool OrdenPagada { get; set; }
        public DateTime Fecha { get; set; }
        public int TotalItems { get; set; }
        public string? MetodoEnvio { get; set; }
        public string? ModalidadEntrega { get; set; }
        public string? CodigoSeguimiento { get; set; }
    }
}
