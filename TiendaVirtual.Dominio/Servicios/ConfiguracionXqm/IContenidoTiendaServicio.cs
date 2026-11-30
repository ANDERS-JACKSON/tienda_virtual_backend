using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.ConfiguracionXqm;

namespace TiendaVirtual.Dominio.Servicios.ConfiguracionXqm
{
    public interface IContenidoTiendaServicio
    {
        Task<ResultadoOperacion<List<PaginaDto>>> ListarPaginasAsync();
        Task<ResultadoOperacion<PaginaDto>> GuardarPaginaAsync(int? id, GuardarPaginaDto dto);
        Task<ResultadoOperacion<bool>> EliminarPaginaAsync(int id);
        Task<ResultadoOperacion<List<PaginaPublicaDto>>> ListarFooterAsync();
        Task<ResultadoOperacion<PaginaPublicaDto>> ObtenerPaginaPublicaAsync(string slug);

        Task<ResultadoOperacion<List<MenuItemDto>>> ListarMenuAsync(bool soloActivos);
        Task<ResultadoOperacion<MenuItemDto>> GuardarMenuAsync(int? id, GuardarMenuItemDto dto);
        Task<ResultadoOperacion<bool>> EliminarMenuAsync(int id);

        Task<ResultadoOperacion<List<PreguntaFrecuenteDto>>> ListarPreguntasAsync(bool soloActivas);
        Task<ResultadoOperacion<PreguntaFrecuenteDto>> GuardarPreguntaAsync(int? id, GuardarPreguntaFrecuenteDto dto);
        Task<ResultadoOperacion<bool>> EliminarPreguntaAsync(int id);
    }
}
