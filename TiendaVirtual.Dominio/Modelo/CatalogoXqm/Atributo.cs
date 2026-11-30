using System.ComponentModel.DataAnnotations;

namespace TiendaVirtual.Dominio.Modelo.CatalogoXqm
{
    public class Atributo
    {
        public const string TipoTexto = "texto";
        public const string TipoColor = "color";
        public const string TipoNumero = "numero";
        public const string NivelVariante = "variante";
        public const string NivelProducto = "producto";

        public int AtributoId { get; set; }

        [Required]
        public string Nombre { get; set; } = null!;

        [Required]
        public string Slug { get; set; } = null!;

        [Required]
        public string Tipo { get; set; } = TipoTexto;

        [Required]
        public string Nivel { get; set; } = NivelVariante;

        public int Orden { get; set; }
        public bool UsarEnFiltro { get; set; } = true;
        public bool Activo { get; set; } = true;

        public virtual ICollection<AtributoValor> Valores { get; set; } = new List<AtributoValor>();
        public virtual ICollection<CategoriaAtributo> Categorias { get; set; } = new List<CategoriaAtributo>();
    }
}
