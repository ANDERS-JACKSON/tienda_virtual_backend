namespace TiendaVirtual.Intercambio.Dto.CatalogoXqm
{
    public class OfertaAdminListadoDto
    {
        public int OfertaId { get; set; }
        public int ProductoId { get; set; }
        public string NombreProducto { get; set; } = null!;
        public string NombreTienda { get; set; } = null!;
        public string? Nombre { get; set; }
        public string Alcance { get; set; } = "producto";
        public decimal? PorcentajeDescuento { get; set; }
        public DateTime FechaInicio { get; set; }
        public DateTime FechaFin { get; set; }
        public bool Activa { get; set; }
        public bool Vigente { get; set; }
    }

    public class InventarioAdminDto
    {
        public int VarianteId { get; set; }
        public int ProductoId { get; set; }
        public string NombreProducto { get; set; } = null!;
        public string NombreTienda { get; set; } = null!;
        public string? NombreVariante { get; set; }
        public string? Sku { get; set; }
        public decimal Precio { get; set; }
        public int CantidadDisponible { get; set; }
        public int CantidadReservada { get; set; }
        public int UmbralStockBajo { get; set; }
        public bool Activa { get; set; }
        public bool EsPatron { get; set; }
    }

    public class CrearProductoAdminDto
    {
        public int VendedorId { get; set; }
        public int CategoriaId { get; set; }
        public string Nombre { get; set; } = null!;
        public string? Slug { get; set; }
        public string? DescripcionCorta { get; set; }
        public string? Descripcion { get; set; }
        public string? MetaTitulo { get; set; }
        public string? MetaDescripcion { get; set; }
        public decimal Precio { get; set; }
        public int Stock { get; set; }
        public bool Activo { get; set; } = true;
    }

    public class AjustarInventarioDto
    {
        public int CantidadDisponible { get; set; }
        public int UmbralStockBajo { get; set; }
    }
}
