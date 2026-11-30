using System.ComponentModel.DataAnnotations;

namespace TiendaVirtual.Intercambio.Dto.SoporteXqm
{
    public class RegistrarLibroReclamacionDto
    {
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

        [Required, EmailAddress, MaxLength(255)]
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

        [Required, MaxLength(5000)]
        public string Detalle { get; set; } = null!;

        [Required, MaxLength(3000)]
        public string PedidoConsumidor { get; set; } = null!;

        public bool Acepta { get; set; }
    }

    public class ConstanciaLibroDto
    {
        public string Numero { get; set; } = null!;
        public DateTime Fecha { get; set; }
        public DateTime FechaLimiteRespuesta { get; set; }
        public bool ConstanciaEnviada { get; set; }
    }
}
