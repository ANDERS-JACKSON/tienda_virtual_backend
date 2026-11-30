using System.ComponentModel.DataAnnotations;

namespace TiendaVirtual.Dominio.Modelo.ConfiguracionXqm
{
    public class MenuItem
    {
        public const string DestinoCategoria = "categoria";
        public const string DestinoPagina = "pagina";
        public const string DestinoUrl = "url";

        public int MenuItemId { get; set; }

        [Required, MaxLength(100)]
        public string Titulo { get; set; } = null!;

        [Required, MaxLength(12)]
        public string TipoDestino { get; set; } = DestinoUrl;

        public int? CategoriaId { get; set; }
        public int? PaginaId { get; set; }

        [MaxLength(500)]
        public string? Url { get; set; }

        public bool Destacado { get; set; }
        public bool AbrirNuevaPestana { get; set; }
        public int Orden { get; set; }
        public bool Activo { get; set; } = true;
        public DateTime FechaCreacion { get; set; }
        public DateTime FechaActualizacion { get; set; }

        public virtual Pagina? Pagina { get; set; }
    }
}
