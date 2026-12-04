using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.CatalogoXqm;
using TiendaVirtual.Intercambio.Dto.Sistema;
using TiendaVirtual.Intercambio.Dto.VendedorXqm;

namespace TiendaVirtual.Dominio.Servicios.CatalogoXqm
{
    public interface ISupervisionCatalogoServicio
    {
        Task<ResultadoOperacion<PaginacionRespuestaDto<OfertaAdminListadoDto>>> ListarOfertasAsync(
            string? busqueda, string? estado, int pagina, int tamanioPagina);
        Task<ResultadoOperacion<bool>> CambiarOfertaActivaAsync(int ofertaId, bool activa);
        Task<ResultadoOperacion<PaginacionRespuestaDto<InventarioAdminDto>>> ListarInventarioAsync(
            string? busqueda, bool soloStockBajo, int pagina, int tamanioPagina);
        Task<ResultadoOperacion<InventarioAdminDto>> AjustarInventarioAsync(int varianteId, AjustarInventarioDto dto);
        Task<ResultadoOperacion<int>> CrearProductoAsync(CrearProductoAdminDto dto);
        Task<ResultadoOperacion<ElegibilidadCreacionProductoDto>> ObtenerElegibilidadCreacionProductoAsync(int vendedorId);
    }
}
