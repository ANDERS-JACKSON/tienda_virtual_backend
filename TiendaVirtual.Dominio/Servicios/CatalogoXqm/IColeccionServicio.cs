using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.CatalogoXqm;
using TiendaVirtual.Intercambio.Dto.Sistema;

namespace TiendaVirtual.Dominio.Servicios.CatalogoXqm
{
    public interface IColeccionServicio
    {
        Task<ResultadoOperacion<PaginacionRespuestaDto<ColeccionPublicaDto>>> ListarPublicasAsync(int pagina, int tamanioPagina);
        Task<ResultadoOperacion<ColeccionDetalleDto>> ObtenerPorSlugAsync(string slug, int pagina, int tamanioPagina);
        Task<ResultadoOperacion<List<ColeccionAdminDto>>> ListarAdminAsync();
        Task<ResultadoOperacion<ColeccionAdminDto>> GuardarAsync(GuardarColeccionDto dto, int? id);
        Task<ResultadoOperacion<bool>> EliminarAsync(int id);
    }
}
