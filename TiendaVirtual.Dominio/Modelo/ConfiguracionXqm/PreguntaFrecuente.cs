using System.ComponentModel.DataAnnotations;

namespace TiendaVirtual.Dominio.Modelo.ConfiguracionXqm
{
    public class PreguntaFrecuente
    {
        public int PreguntaFrecuenteId { get; set; }

        [MaxLength(100)]
        public string? Categoria { get; set; }

        [Required, MaxLength(300)]
        public string Pregunta { get; set; } = null!;

        [Required]
        public string Respuesta { get; set; } = null!;

        public int Orden { get; set; }
        public bool Activo { get; set; } = true;
        public DateTime FechaCreacion { get; set; }
        public DateTime FechaActualizacion { get; set; }
    }
}
