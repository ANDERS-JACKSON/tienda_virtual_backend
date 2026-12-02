using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Modelo.SoporteXqm;
using TiendaVirtual.Dominio.Modelo.VendedorXqm;
using TiendaVirtual.Dominio.Utilidad;

namespace TiendaVirtual.Dominio.Modelo.VentaXqm
{
    public class Suborden
    {
        public Guid SubordenId { get; set; }

        [Required]
        public Guid OrdenId { get; set; }

        [Required]
        public int VendedorId { get; set; }

        [Required]
        public string NumeroSuborden { get; set; } = null!;

        public decimal Subtotal { get; set; }
        public decimal MontoEnvio { get; set; }
        public decimal MontoComision { get; set; }
        public decimal MontoVendedor { get; set; }

        [EnumValorValido]
        public TipoEstadoSuborden Estado { get; set; }

        public DateTime? FechaEnvio { get; set; }
        public DateTime? FechaEntrega { get; set; }

        public int? MetodoEnvioId { get; set; }

        /// <summary>Porcentaje de comisión aplicado (foto del plan del vendedor al comprar).</summary>
        public decimal? TasaComision { get; set; }

        public virtual Orden Orden { get; set; } = null!;
        public virtual Vendedor Vendedor { get; set; } = null!;
        public virtual MetodoEnvio? MetodoEnvio { get; set; }
        public virtual ICollection<ItemOrden> Items { get; set; } = new List<ItemOrden>();
        public virtual ICollection<Envio> Envios { get; set; } = new List<Envio>();
        public virtual ResenaVendedor? ResenaVendedor { get; set; }
    }
}
