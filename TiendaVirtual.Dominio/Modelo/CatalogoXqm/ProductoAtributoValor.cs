namespace TiendaVirtual.Dominio.Modelo.CatalogoXqm
{
    public class ProductoAtributoValor
    {
        public int ProductoId { get; set; }
        public int AtributoValorId { get; set; }

        public virtual Producto Producto { get; set; } = null!;
        public virtual AtributoValor AtributoValor { get; set; } = null!;
    }
}
