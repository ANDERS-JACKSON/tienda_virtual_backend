namespace TiendaVirtual.Dominio.Modelo.CatalogoXqm
{
    public class VarianteAtributoValor
    {
        public int VarianteId { get; set; }
        public int AtributoValorId { get; set; }

        public virtual VarianteProducto Variante { get; set; } = null!;
        public virtual AtributoValor AtributoValor { get; set; } = null!;
    }
}
