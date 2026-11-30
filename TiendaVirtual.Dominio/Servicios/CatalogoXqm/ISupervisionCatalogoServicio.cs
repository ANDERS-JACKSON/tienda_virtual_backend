using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.CatalogoXqm;

namespace TiendaVirtual.Dominio.Servicios.CatalogoXqm
{
    public interface ISupervisionCatalogoServicio
    {
        Task<ResultadoOperacion<List<OfertaAdminListadoDto>>> ListarOfertasAsync();
        Task<ResultadoOperacion<bool>> CambiarOfertaActivaAsync(int ofertaId, bool activa);
        Task<ResultadoOperacion<List<InventarioAdminDto>>> ListarInventarioAsync();
        Task<ResultadoOperacion<InventarioAdminDto>> AjustarInventarioAsync(int varianteId, AjustarInventarioDto dto);
        Task<ResultadoOperacion<int>> CrearProductoAsync(CrearProductoAdminDto dto);
    }
}
