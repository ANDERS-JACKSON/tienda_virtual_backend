namespace TiendaVirtual.Intercambio.Dto.ReporteXqm
{
    /// <summary>Liquidación por tienda (multitienda): lo vendido, la comisión y el neto a pagar.</summary>
    public class ReporteLiquidacionTiendasDto
    {
        public ReportePeriodoDto Periodo { get; set; } = null!;
        public List<ReporteKpiDto> Kpis { get; set; } = new();
        public List<ReporteLiquidacionFilaDto> Tiendas { get; set; } = new();
    }

    public class ReporteLiquidacionFilaDto
    {
        public int VendedorId { get; set; }
        public string NombreTienda { get; set; } = null!;
        public string? Plan { get; set; }
        public int Pedidos { get; set; }
        public int Unidades { get; set; }
        public decimal Ventas { get; set; }
        public decimal Comision { get; set; }
        public decimal TasaPromedio { get; set; }
        public decimal Neto { get; set; }
        /// <summary>Neto de pedidos ya entregados (liquidable).</summary>
        public decimal NetoLiquidable { get; set; }
        /// <summary>Neto de pedidos en preparación o en camino.</summary>
        public decimal NetoEnCurso { get; set; }
        public int EnDisputa { get; set; }
    }
}
