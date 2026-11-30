using System.ComponentModel.DataAnnotations;

namespace TiendaVirtual.Dominio.Modelo.ConfiguracionXqm
{
    public class Pagina
    {
        public const string EstadoBorrador = "borrador";
        public const string EstadoPublicada = "publicada";

        public int PaginaId { get; set; }

        [Required, MaxLength(150)]
        public string Titulo { get; set; } = null!;

        [Required, MaxLength(150)]
        public string Slug { get; set; } = null!;

        public string? Contenido { get; set; }

        [MaxLength(160)]
        public string? MetaTitulo { get; set; }

        [MaxLength(300)]
        public string? MetaDescripcion { get; set; }

        public bool MostrarFooter { get; set; }
        public int OrdenFooter { get; set; }

        [Required, MaxLength(12)]
        public string Estado { get; set; } = EstadoBorrador;

        public DateTime FechaCreacion { get; set; }
        public DateTime FechaActualizacion { get; set; }
    }
}
