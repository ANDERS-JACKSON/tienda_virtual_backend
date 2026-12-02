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

        /// <summary>Tareas pendientes de la tienda (con enlace en el front).</summary>
        public List<ReporteEscritorioAtencionDto> Atencion { get; set; } = new();
        /// <summary>Resumen de cobros de la tienda.</summary>
        public ReporteVendedorCobrosDto Cobros { get; set; } = new();
    }

    public class ReporteVendedorCobrosDto
    {
        /// <summary>Neto de pedidos entregados (liquidable por la plataforma).</summary>
        public decimal NetoLiquidable { get; set; }
        /// <summary>Neto de pedidos pagados que aún se preparan o están en camino.</summary>
        public decimal NetoEnCurso { get; set; }
        public decimal VentasPeriodo { get; set; }
        public decimal ComisionPeriodo { get; set; }
        public decimal NetoPeriodo { get; set; }
        /// <summary>Comisión del plan vigente (%).</summary>
        public decimal? TasaComisionPlan { get; set; }
        public string? PlanNombre { get; set; }
    }
}
