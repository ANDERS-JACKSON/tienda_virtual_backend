using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.ReporteXqm;

namespace TiendaVirtual.Dominio.Servicios.ReporteXqm
{
    public interface IReporteVendedorServicio
    {
        Task<ResultadoOperacion<ReporteVendedorEscritorioDto>> EscritorioAsync(
            Guid usuarioId, string? filtro = "mes");
    }
}
