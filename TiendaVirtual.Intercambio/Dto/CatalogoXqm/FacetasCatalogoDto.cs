namespace TiendaVirtual.Intercambio.Dto.CatalogoXqm
{
    public class FacetasCatalogoDto
    {
        public List<FacetaTiendaDto> Tiendas { get; set; } = new();
        public List<FacetaAtributoDto> Atributos { get; set; } = new();
    }

    public class FacetaTiendaDto
    {
        public int VendedorId { get; set; }
        public string Nombre { get; set; } = null!;
        public int Total { get; set; }
    }

    public class FacetaAtributoDto
    {
        public string Slug { get; set; } = null!;
        public string Nombre { get; set; } = null!;
        public string Tipo { get; set; } = null!;
        public string Nivel { get; set; } = null!;
        public List<FacetaAtributoValorDto> Valores { get; set; } = new();
    }

    public class FacetaAtributoValorDto
    {
        public string Slug { get; set; } = null!;
        public string Nombre { get; set; } = null!;
        public string? CodigoHex { get; set; }
        public int Total { get; set; }
        public bool Seleccionado { get; set; }
    }
}
