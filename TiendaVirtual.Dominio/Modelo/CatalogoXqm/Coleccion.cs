using System.ComponentModel.DataAnnotations;

namespace TiendaVirtual.Dominio.Modelo.CatalogoXqm
{
    public class Coleccion
    {
        public int ColeccionId { get; set; }

        [Required, MaxLength(150)]
        public string Nombre { get; set; } = null!;

        [Required, MaxLength(150)]
        public string Slug { get; set; } = null!;

        [MaxLength(500)]
        public string? Descripcion { get; set; }

        [MaxLength(500)]
        public string? ImagenUrl { get; set; }

        public int Orden { get; set; }
        public bool Activa { get; set; } = true;

        [MaxLength(160)]
        public string? MetaTitulo { get; set; }

        [MaxLength(300)]
        public string? MetaDescripcion { get; set; }

        public DateTime FechaCreacion { get; set; }

        public virtual ICollection<ColeccionProducto> Productos { get; set; } = new List<ColeccionProducto>();
    }

    public class ColeccionProducto
    {
        public int ColeccionId { get; set; }
        public int ProductoId { get; set; }
        public int Orden { get; set; }

        public virtual Coleccion Coleccion { get; set; } = null!;
        public virtual Producto Producto { get; set; } = null!;
    }
}
