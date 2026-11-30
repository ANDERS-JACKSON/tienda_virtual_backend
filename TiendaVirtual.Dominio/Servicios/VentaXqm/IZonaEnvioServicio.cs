using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.VentaXqm;

namespace TiendaVirtual.Dominio.Servicios.VentaXqm
{
    public interface IZonaEnvioServicio
    {
        Task<ResultadoOperacion<TarifaEnvioPublicaDto>> ObtenerTarifaAsync(
            string? departamento, string? provincia, string? distrito, int metodoEnvioId);
        Task<ResultadoOperacion<List<ZonaEnvioDto>>> ListarAdminAsync();
        Task<ResultadoOperacion<ZonaEnvioDto>> GuardarAsync(GuardarZonaEnvioDto dto, int? id);
        Task<ResultadoOperacion<bool>> EliminarAsync(int id);
    }
}
