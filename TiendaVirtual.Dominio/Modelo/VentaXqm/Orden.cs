using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Modelo.PagoXqm;
using TiendaVirtual.Dominio.Modelo.SeguridadXqm;
using TiendaVirtual.Dominio.Utilidad;

namespace TiendaVirtual.Dominio.Modelo.VentaXqm
{
    public class Orden
    {
        public Guid OrdenId { get; set; }

        [Required]
        public string NumeroOrden { get; set; } = null!;

        [Required]
        public Guid ClienteId { get; set; }

        public decimal Subtotal { get; set; }
        public decimal TotalEnvio { get; set; }
        public decimal TotalDescuento { get; set; }
        public decimal Total { get; set; }

        public int? CuponPedidoId { get; set; }
        public string? CodigoCupon { get; set; }
        public decimal DescuentoCupon { get; set; }

        [Required]
        public string CorreoCliente { get; set; } = null!;

        public string? TelefonoCliente { get; set; }

        [Required]
        public string DireccionEnvio { get; set; } = null!;   // JSONB

        /// <summary>domicilio o recojo.</summary>
        public string ModalidadEntrega { get; set; } = "domicilio";

        public int? PuntoRecojoId { get; set; }
        public string? PuntoRecojoNombre { get; set; }
        public string? PuntoRecojoDireccion { get; set; }
        public string? PuntoRecojoHorario { get; set; }
        public string? HorarioRecojoNota { get; set; }

        [MaxLength(1000)]
        public string? Notas { get; set; }

        [EnumValorValido]
        public TipoEstadoOrden Estado { get; set; }

        public DateTime Fecha { get; set; }

        public virtual Usuario Cliente { get; set; } = null!;
        public virtual CuponPedido? CuponPedido { get; set; }
        public virtual ICollection<Suborden> Subordenes { get; set; } = new List<Suborden>();
        public virtual ICollection<Transaccion> Transacciones { get; set; } = new List<Transaccion>();
        public virtual ICollection<OrdenHistorial> Historial { get; set; } = new List<OrdenHistorial>();

        /// <summary>Motivo registrado al cancelar (admin o sistema).</summary>
        public string? MotivoCancelacion { get; set; }
    }
}
