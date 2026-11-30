namespace TiendaVirtual.Dominio.Modelo.CatalogoXqm
{
    /// <summary>
    /// Variantes alcanzadas por una oferta de alcance "variante".
    /// Una oferta de alcance "producto" no tiene filas aquí.
    /// </summary>
    public class OfertaVariante
    {
        public int OfertaId { get; set; }
        public int VarianteId { get; set; }

        public virtual Oferta Oferta { get; set; } = null!;
        public virtual VarianteProducto Variante { get; set; } = null!;
    }
}
