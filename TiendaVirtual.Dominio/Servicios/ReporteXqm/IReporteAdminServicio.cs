using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.ReporteXqm;

namespace TiendaVirtual.Dominio.Servicios.ReporteXqm
{
    public interface IReporteAdminServicio
    {
        Task<ResultadoOperacion<ReporteAdminTotalesDto>> ObtenerTotalesDashboardAsync();
        Task<ResultadoOperacion<ReporteAdminDashboardDto>> ObtenerDashboardAsync(int? anio = null, int dias = 30);
        Task<ResultadoOperacion<ReporteEscritorioDto>> EscritorioAsync(string? filtro = "mes");
        Task<ResultadoOperacion<ReporteVentasPeriodoDto>> VentasAsync(int anio, int mes);
        Task<ResultadoOperacion<ReporteClientesPeriodoDto>> ClientesAsync(int anio, int mes);
        Task<ResultadoOperacion<ReporteProductosPeriodoDto>> ProductosAsync(int anio, int mes);
        Task<ResultadoOperacion<ReporteCategoriasTiendasDto>> CategoriasTiendasAsync(int anio, int mes);
        Task<ResultadoOperacion<ReporteEnviosPeriodoDto>> EnviosAsync(int anio, int mes);
        Task<ResultadoOperacion<ReporteLiquidacionTiendasDto>> LiquidacionTiendasAsync(int anio, int mes);
        Task<ResultadoOperacion<ReporteCuponesPeriodoDto>> CuponesAsync(int anio, int mes);
        Task<ResultadoOperacion<ReporteInventarioPeriodoDto>> InventarioAsync(
            int anio, int mes, int pagina = 1, int tamanioPagina = 20, string? busqueda = null);
    }
}
