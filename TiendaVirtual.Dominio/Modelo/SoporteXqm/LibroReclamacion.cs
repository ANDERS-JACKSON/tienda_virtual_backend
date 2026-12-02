using System.ComponentModel.DataAnnotations;

namespace TiendaVirtual.Dominio.Modelo.SoporteXqm
{
    /// <summary>Hoja del Libro de Reclamaciones virtual. Se registra sin cuenta.</summary>
    public class LibroReclamacion
    {
        public Guid LibroReclamacionId { get; set; }

        [Required, MaxLength(20)]
        public string Numero { get; set; } = null!;

        [Required, MaxLength(10)]
        public string Tipo { get; set; } = null!;

        [Required, MaxLength(200)]
        public string NombreConsumidor { get; set; } = null!;

        [Required, MaxLength(10)]
        public string TipoDocumento { get; set; } = null!;

        [Required, MaxLength(20)]
        public string NumeroDocumento { get; set; } = null!;

        [Required, MaxLength(300)]
        public string Domicilio { get; set; } = null!;

        [Required, MaxLength(255)]
        public string Correo { get; set; } = null!;

        [MaxLength(20)]
        public string? Telefono { get; set; }

        public bool EsMenorDeEdad { get; set; }

        [MaxLength(200)]
        public string? NombreApoderado { get; set; }

        [Required, MaxLength(10)]
        public string BienContratado { get; set; } = null!;

        [Required, MaxLength(500)]
        public string DescripcionBien { get; set; } = null!;

        public decimal? MontoReclamado { get; set; }

        [MaxLength(20)]
        public string? NumeroOrden { get; set; }

        [Required]
        public string Detalle { get; set; } = null!;

        [Required]
        public string PedidoConsumidor { get; set; } = null!;

        [Required, MaxLength(12)]
        public string Estado { get; set; } = "pendiente";

        public DateTime Fecha { get; set; }
        public DateTime FechaLimiteRespuesta { get; set; }
        public DateTime? ConstanciaEnviadaEn { get; set; }

        // Respuesta del proveedor (plazo legal: 15 días hábiles).
        public string? Respuesta { get; set; }
        public DateTime? FechaRespuesta { get; set; }
        public Guid? RespondidoPor { get; set; }
        public DateTime? RespuestaEnviadaEn { get; set; }

        // Vínculos (multitienda): pedido y tienda involucrada, si se identificó.
        public Guid? OrdenId { get; set; }
        public int? VendedorId { get; set; }

        [MaxLength(45)]
        public string? DireccionIp { get; set; }
    }
}
