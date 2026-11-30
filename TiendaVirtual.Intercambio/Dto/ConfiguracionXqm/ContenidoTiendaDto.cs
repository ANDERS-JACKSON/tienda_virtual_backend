using System.ComponentModel.DataAnnotations;

namespace TiendaVirtual.Intercambio.Dto.ConfiguracionXqm
{
    public class PaginaDto
    {
        public int PaginaId { get; set; }
        public string Titulo { get; set; } = null!;
        public string Slug { get; set; } = null!;
        public string? Contenido { get; set; }
        public string? MetaTitulo { get; set; }
        public string? MetaDescripcion { get; set; }
        public bool MostrarFooter { get; set; }
        public int OrdenFooter { get; set; }
        public string Estado { get; set; } = null!;
    }

    public class GuardarPaginaDto
    {
        [Required, MaxLength(150)]
        public string Titulo { get; set; } = null!;

        [MaxLength(150)]
        public string? Slug { get; set; }

        public string? Contenido { get; set; }

        [MaxLength(160)]
        public string? MetaTitulo { get; set; }

        [MaxLength(300)]
        public string? MetaDescripcion { get; set; }

        public bool MostrarFooter { get; set; }
        public int OrdenFooter { get; set; }

        [Required, MaxLength(12)]
        public string Estado { get; set; } = PaginaPublicaDto.Borrador;
    }

    public class PaginaPublicaDto
    {
        public const string Borrador = "borrador";
        public int PaginaId { get; set; }
        public string Titulo { get; set; } = null!;
        public string Slug { get; set; } = null!;
        public string? Contenido { get; set; }
        public string? MetaTitulo { get; set; }
        public string? MetaDescripcion { get; set; }
    }

    public class MenuItemDto
    {
        public int MenuItemId { get; set; }
        public string Titulo { get; set; } = null!;
        public string TipoDestino { get; set; } = null!;
        public int? CategoriaId { get; set; }
        public int? PaginaId { get; set; }
        public string? Url { get; set; }
        public string Href { get; set; } = null!;
        public bool Destacado { get; set; }
        public bool AbrirNuevaPestana { get; set; }
        public int Orden { get; set; }
        public bool Activo { get; set; }
    }

    public class GuardarMenuItemDto
    {
        [Required, MaxLength(100)]
        public string Titulo { get; set; } = null!;

        [Required, MaxLength(12)]
        public string TipoDestino { get; set; } = "url";

        public int? CategoriaId { get; set; }
        public int? PaginaId { get; set; }

        [MaxLength(500)]
        public string? Url { get; set; }

        public bool Destacado { get; set; }
        public bool AbrirNuevaPestana { get; set; }
        public int Orden { get; set; }
        public bool Activo { get; set; } = true;
    }

    public class PreguntaFrecuenteDto
    {
        public int PreguntaFrecuenteId { get; set; }
        public string? Categoria { get; set; }
        public string Pregunta { get; set; } = null!;
        public string Respuesta { get; set; } = null!;
        public int Orden { get; set; }
        public bool Activo { get; set; }
    }

    public class GuardarPreguntaFrecuenteDto
    {
        [MaxLength(100)]
        public string? Categoria { get; set; }

        [Required, MaxLength(300)]
        public string Pregunta { get; set; } = null!;

        [Required]
        public string Respuesta { get; set; } = null!;

        public int Orden { get; set; }
        public bool Activo { get; set; } = true;
    }
}
