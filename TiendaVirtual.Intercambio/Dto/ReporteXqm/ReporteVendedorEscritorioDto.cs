namespace TiendaVirtual.Intercambio.Dto.ReporteXqm
{
    public class ReporteVendedorEscritorioDto
    {
        public string PeriodoEtiqueta { get; set; } = null!;
        public decimal IngresosTotales { get; set; }
        public int PedidosPagados { get; set; }
        public int ProductosActivos { get; set; }
        public decimal CalificacionPromedio { get; set; }
        public ReporteEscritorioVentasDto Ventas { get; set; } = new();
        public List<ReporteCategoriaDto> VentasPorCategoria { get; set; } = new();
    }
}
