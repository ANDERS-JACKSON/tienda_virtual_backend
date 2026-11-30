using System.ComponentModel.DataAnnotations;
using TiendaVirtual.Intercambio.Dto.Sistema;

namespace TiendaVirtual.Intercambio.Dto.CatalogoXqm
{
    public class ColeccionPublicaDto
    {
        public int ColeccionId { get; set; }
        public string Nombre { get; set; } = null!;
        public string Slug { get; set; } = null!;
        public string? Descripcion { get; set; }
        public string? ImagenUrl { get; set; }
        public int Orden { get; set; }
        public string? MetaTitulo { get; set; }
        public string? MetaDescripcion { get; set; }
        public int TotalProductos { get; set; }
    }

    public class ColeccionAdminDto : ColeccionPublicaDto
    {
        public bool Activa { get; set; }
        public List<int> ProductoIds { get; set; } = new();
    }

    public class ColeccionDetalleDto
    {
        public ColeccionPublicaDto Coleccion { get; set; } = null!;
        public PaginacionRespuestaDto<ProductoListadoDto> Productos { get; set; } = null!;
    }

    public class GuardarColeccionDto
    {
        [Required, MaxLength(150)]
        public string Nombre { get; set; } = null!;

        [MaxLength(150)]
        public string? Slug { get; set; }

        [MaxLength(500)]
        public string? Descripcion { get; set; }

        public int Orden { get; set; }
        public bool Activa { get; set; } = true;

        [MaxLength(500)]
        public string? ImagenUrl { get; set; }

        [MaxLength(160)]
        public string? MetaTitulo { get; set; }

        [MaxLength(300)]
        public string? MetaDescripcion { get; set; }

        public List<int> ProductoIds { get; set; } = new();
    }
}
