using System.ComponentModel.DataAnnotations;

namespace TiendaVirtual.Dominio.Modelo.CatalogoXqm
{
    public class AtributoValor
    {
        public int AtributoValorId { get; set; }
        public int AtributoId { get; set; }

        [Required]
        public string Valor { get; set; } = null!;

        [Required]
        public string Slug { get; set; } = null!;

        public string? CodigoHex { get; set; }
        public bool Activo { get; set; } = true;
        public int Orden { get; set; }

        public virtual Atributo Atributo { get; set; } = null!;
        public virtual ICollection<ProductoAtributoValor> Productos { get; set; } = new List<ProductoAtributoValor>();
        public virtual ICollection<VarianteAtributoValor> Variantes { get; set; } = new List<VarianteAtributoValor>();
    }
}
