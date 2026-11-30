using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TiendaVirtual.Dominio.Modelo.CatalogoXqm
{
    public class Categoria
    {
        public int CategoriaId { get; set; }
        public int? CategoriaPadreId { get; set; }

        [Required]
        public string Nombre { get; set; } = null!;

        [Required]
        public string Slug { get; set; } = null!;

        public string? Descripcion { get; set; }

        /// <summary>Ruta jerárquica, por ejemplo tejidos-a-crochet/chompas.</summary>
        [MaxLength(400)]
        public string? Ruta { get; set; }

        public int Nivel { get; set; } = 1;
        public string? ImagenUrl { get; set; }

        [MaxLength(250)]
        public string? TextoAlt { get; set; }

        public int Orden { get; set; }
        public bool Activa { get; set; }
        public bool MostrarEnMenu { get; set; } = true;

        [MaxLength(160)]
        public string? MetaTitulo { get; set; }

        [MaxLength(300)]
        public string? MetaDescripcion { get; set; }

        public virtual Categoria? CategoriaPadre { get; set; }
        public virtual ICollection<Categoria> Subcategorias { get; set; } = new List<Categoria>();
        public virtual ICollection<Producto> Productos { get; set; } = new List<Producto>();
        public virtual ICollection<CategoriaAtributo> AtributosFiltro { get; set; } = new List<CategoriaAtributo>();
    }
}
