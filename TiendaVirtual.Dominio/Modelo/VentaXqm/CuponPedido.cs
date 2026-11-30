using System.ComponentModel.DataAnnotations;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Utilidad;

namespace TiendaVirtual.Dominio.Modelo.VentaXqm
{
    /// <summary>
    /// Cupón de descuento aplicable al carrito / pedido (no suscripciones).
    /// </summary>
    public class CuponPedido
    {
        public int CuponPedidoId { get; set; }

        [Required]
        public string Codigo { get; set; } = null!;

        [EnumValorValido]
        public TipoDescuentoCupon TipoDescuento { get; set; }

        public decimal ValorDescuento { get; set; }
        public decimal? MontoMinimo { get; set; }

        /// <summary>Tope en soles cuando el descuento es un porcentaje. Nulo si no hay tope.</summary>
        public decimal? DescuentoMaximo { get; set; }

        public int? UsosMaximos { get; set; }

        /// <summary>Cuántas órdenes no canceladas puede hacer el mismo cliente con este código.</summary>
        public int? LimitePorUsuario { get; set; }

        public int UsosRealizados { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? ValidoHasta { get; set; }
        public bool Activo { get; set; }

        /// <summary>
        /// Si es true, el cupón solo se aplica con una sesión iniciada.
        /// </summary>
        public bool RequiereAutenticacion { get; set; }

        public string? Descripcion { get; set; }
        public DateTime FechaCreacion { get; set; }

        public virtual ICollection<Carrito> Carritos { get; set; } = new List<Carrito>();
        public virtual ICollection<Orden> Ordenes { get; set; } = new List<Orden>();
    }
}
