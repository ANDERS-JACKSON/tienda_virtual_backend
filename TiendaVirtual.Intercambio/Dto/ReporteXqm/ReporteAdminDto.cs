using TiendaVirtual.Intercambio.Dto.Sistema;
using TiendaVirtual.Intercambio.Dto.VentaXqm;

namespace TiendaVirtual.Intercambio.Dto.ReporteXqm
{
    public class ReporteAdminDashboardDto
    {
        public int Anio { get; set; }
        public ReporteAdminResumenDto Resumen { get; set; } = new();
        public List<ReporteSerieTemporalDto> IngresosMensuales { get; set; } = new();
        public List<ReporteSerieTemporalDto> OrdenesDiarias { get; set; } = new();
        public List<ReporteProductoTopDto> ProductosMasVendidos { get; set; } = new();
        public List<ReporteClienteTopDto> ClientesTop { get; set; } = new();
        public List<ReporteVendedorTopDto> VendedoresTop { get; set; } = new();
        public List<ReporteCategoriaDto> VentasPorCategoria { get; set; } = new();
        public List<ReporteEstadoDto> OrdenesPorEstado { get; set; } = new();
    }

    public class ReporteAdminResumenDto
    {
        public decimal IngresosMes { get; set; }
        public decimal IngresosHoy { get; set; }
        public int OrdenesMes { get; set; }
        public int OrdenesHoy { get; set; }
        public int VendedoresActivos { get; set; }
        public int ProductosPublicados { get; set; }
        public int ClientesConCompras { get; set; }
        public int VerificacionesPendientes { get; set; }
        public decimal TicketPromedioMes { get; set; }
        public decimal ComisionPlataformaMes { get; set; }
    }

    /// <summary>KPIs ligeros para el dashboard admin (sin gráficos ni rankings).</summary>
    public class ReporteAdminTotalesDto
    {
        public int VerificacionesPendientes { get; set; }
        public int VendedoresActivos { get; set; }
        public int ProductosPublicados { get; set; }
        public int OrdenesMes { get; set; }
        public decimal IngresosMes { get; set; }
    }

    public class ReporteSerieTemporalDto
    {
        public string Etiqueta { get; set; } = null!;
        public DateTime Fecha { get; set; }
        public decimal Monto { get; set; }
        public int Cantidad { get; set; }
    }

    public class ReporteProductoTopDto
    {
        public string NombreProducto { get; set; } = null!;
        public int UnidadesVendidas { get; set; }
        public decimal Ingresos { get; set; }
        public string? ImagenUrl { get; set; }
    }

    public class ReporteClienteTopDto
    {
        public Guid ClienteId { get; set; }
        public string NombreCliente { get; set; } = null!;
        public string Correo { get; set; } = null!;
        public int TotalOrdenes { get; set; }
        public decimal GastoTotal { get; set; }
    }

    public class ReporteVendedorTopDto
    {
        public int VendedorId { get; set; }
        public string NombreTienda { get; set; } = null!;
        public int VentasEntregadas { get; set; }
        public decimal IngresosGenerados { get; set; }
        public decimal ComisionPlataforma { get; set; }
    }

    public class ReporteCategoriaDto
    {
        public int CategoriaId { get; set; }
        public string NombreCategoria { get; set; } = null!;
        public int UnidadesVendidas { get; set; }
        public decimal Ingresos { get; set; }
    }

    public class ReporteEstadoDto
    {
        public EnumeracionDto Estado { get; set; } = null!;
        public int Cantidad { get; set; }
        public decimal MontoTotal { get; set; }
    }

    public class ReportePeriodoDto
    {
        public int Anio { get; set; }
        public int Mes { get; set; }
        public string Etiqueta { get; set; } = null!;
        public DateTime Desde { get; set; }
        public DateTime HastaExclusivo { get; set; }
    }

    public class ReporteKpiDto
    {
        public string Clave { get; set; } = null!;
        public string Etiqueta { get; set; } = null!;
        public decimal Valor { get; set; }
        public string Formato { get; set; } = "entero";
        public decimal? Variacion { get; set; }
    }

    public class ReporteVentasPeriodoDto
    {
        public ReportePeriodoDto Periodo { get; set; } = null!;
        public List<ReporteKpiDto> Kpis { get; set; } = new();
        public List<ReporteSerieTemporalDto> Serie { get; set; } = new();
        public List<ReporteEstadoDto> PorEstado { get; set; } = new();
    }

    public class ReporteClienteFilaDto
    {
        public Guid? ClienteId { get; set; }
        public string Nombre { get; set; } = null!;
        public string Correo { get; set; } = null!;
        public string? Telefono { get; set; }
        public int Pedidos { get; set; }
        public decimal Total { get; set; }
        public decimal Ticket { get; set; }
        public DateTime? UltimaCompra { get; set; }
        public bool Nuevo { get; set; }
    }

    public class ReporteClientesPeriodoDto
    {
        public ReportePeriodoDto Periodo { get; set; } = null!;
        public List<ReporteKpiDto> Kpis { get; set; } = new();
        public List<ReporteClienteFilaDto> Filas { get; set; } = new();
    }

    public class ReporteProductoFilaDto
    {
        public int? ProductoId { get; set; }
        public string Nombre { get; set; } = null!;
        public string? Tienda { get; set; }
        public int Unidades { get; set; }
        public int Pedidos { get; set; }
        public decimal Ingresos { get; set; }
    }

    public class ReporteProductosPeriodoDto
    {
        public ReportePeriodoDto Periodo { get; set; } = null!;
        public List<ReporteKpiDto> Kpis { get; set; } = new();
        public List<ReporteProductoFilaDto> Filas { get; set; } = new();
    }

    public class ReporteAgrupadoFilaDto
    {
        public string Nombre { get; set; } = null!;
        public int Unidades { get; set; }
        public int Pedidos { get; set; }
        public decimal Ingresos { get; set; }
    }

    public class ReporteCategoriasTiendasDto
    {
        public ReportePeriodoDto Periodo { get; set; } = null!;
        public List<ReporteKpiDto> Kpis { get; set; } = new();
        public List<ReporteAgrupadoFilaDto> Categorias { get; set; } = new();
        public List<ReporteAgrupadoFilaDto> Tiendas { get; set; } = new();
    }

    public class ReporteEnvioFilaDto
    {
        public string Nombre { get; set; } = null!;
        public int Pedidos { get; set; }
        public decimal CobradoEnvio { get; set; }
        public decimal Ventas { get; set; }
    }

    public class ReporteEnviosPeriodoDto
    {
        public ReportePeriodoDto Periodo { get; set; } = null!;
        public List<ReporteKpiDto> Kpis { get; set; } = new();
        public List<ReporteEnvioFilaDto> Metodos { get; set; } = new();
        public List<ReporteEnvioFilaDto> Destinos { get; set; } = new();
    }

    public class ReporteCuponFilaDto
    {
        public string Codigo { get; set; } = null!;
        public string? Tipo { get; set; }
        public decimal? Valor { get; set; }
        public bool? Activo { get; set; }
        public DateTime? Vence { get; set; }
        public int Usos { get; set; }
        public decimal Descuento { get; set; }
        public decimal Ventas { get; set; }
    }

    public class ReporteCuponesPeriodoDto
    {
        public ReportePeriodoDto Periodo { get; set; } = null!;
        public List<ReporteKpiDto> Kpis { get; set; } = new();
        public List<ReporteCuponFilaDto> Filas { get; set; } = new();
    }

    public class ReporteInventarioFilaDto
    {
        public int VarianteId { get; set; }
        public string Producto { get; set; } = null!;
        public string? Variante { get; set; }
        public string? Sku { get; set; }
        public string Tienda { get; set; } = null!;
        public int Stock { get; set; }
        public int Reservado { get; set; }
        public int Umbral { get; set; }
        public bool StockBajo { get; set; }
        public int VendidasPeriodo { get; set; }
    }

    public class ReporteInventarioPeriodoDto
    {
        public ReportePeriodoDto Periodo { get; set; } = null!;
        public List<ReporteKpiDto> Kpis { get; set; } = new();
        public List<ReporteInventarioFilaDto> Filas { get; set; } = new();
        public int Pagina { get; set; }
        public int TamanioPagina { get; set; }
        public int TotalRegistros { get; set; }
        public bool HayMas { get; set; }
    }

    public class ReporteEscritorioPuntoDto
    {
        public string Etiqueta { get; set; } = null!;
        public decimal Actual { get; set; }
        public decimal Anterior { get; set; }
    }

    public class ReporteEscritorioVentasDto
    {
        public string EtiquetaActual { get; set; } = null!;
        public string EtiquetaAnterior { get; set; } = null!;
        public string Comparacion { get; set; } = null!;
        public List<ReporteEscritorioPuntoDto> Puntos { get; set; } = new();
    }

    public class ReporteEscritorioAtencionDto
    {
        public string Clave { get; set; } = null!;
        public string Etiqueta { get; set; } = null!;
        public string Detalle { get; set; } = null!;
        public int Total { get; set; }
        public string Tono { get; set; } = "gris";
    }

    public class ReporteEscritorioDto
    {
        public string PeriodoEtiqueta { get; set; } = null!;
        public ReporteEscritorioVentasDto Ventas { get; set; } = new();
        public List<ReporteEstadoDto> PedidosPorEstado { get; set; } = new();
        public List<OrdenAdminListadoDto> UltimosPedidos { get; set; } = new();
        public List<ReporteEscritorioAtencionDto> Atencion { get; set; } = new();
        public ReporteEscritorioMarketplaceDto Marketplace { get; set; } = new();
    }

    /// <summary>Indicadores de plataforma multitienda (periodo actual vs anterior).</summary>
    public class ReporteEscritorioMarketplaceDto
    {
        public decimal VentasBrutas { get; set; }
        public decimal VentasBrutasAnterior { get; set; }
        public decimal Comision { get; set; }
        public decimal ComisionAnterior { get; set; }
        public int PedidosPagados { get; set; }
        public int PedidosPagadosAnterior { get; set; }
        public decimal TicketPromedio { get; set; }
        public decimal IngresoSuscripciones { get; set; }
        public decimal DescuentoCupones { get; set; }
        public int TiendasConVentas { get; set; }
        public int TiendasActivas { get; set; }
        public int ClientesNuevos { get; set; }
        public List<ReporteEscritorioTiendaDto> TopTiendas { get; set; } = new();
    }

    public class ReporteEscritorioTiendaDto
    {
        public int VendedorId { get; set; }
        public string NombreTienda { get; set; } = null!;
        public string? SlugTienda { get; set; }
        public int Pedidos { get; set; }
        public decimal Ventas { get; set; }
        public decimal Comision { get; set; }
    }
}
