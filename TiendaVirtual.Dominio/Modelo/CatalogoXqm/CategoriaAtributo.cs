namespace TiendaVirtual.Dominio.Modelo.CatalogoXqm
{
    public class CategoriaAtributo
    {
        public int CategoriaId { get; set; }
        public int AtributoId { get; set; }

        public virtual Categoria Categoria { get; set; } = null!;
        public virtual Atributo Atributo { get; set; } = null!;
    }
}
