using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.CatalogoXqm;

namespace TiendaVirtual.Dominio.Servicios.CatalogoXqm
{
    public interface IAtributoServicio
    {
        Task<ResultadoOperacion<List<AtributoDto>>> ListarPublicosAsync();
        Task<ResultadoOperacion<List<AtributoDto>>> ListarParaCategoriaAsync(int categoriaId);
        Task<ResultadoOperacion<List<AtributoDto>>> ListarAdminAsync();
        Task<ResultadoOperacion<AtributoDto>> ObtenerAdminAsync(int id);
        Task<ResultadoOperacion<AtributoDto>> GuardarAsync(GuardarAtributoDto dto, int? id);
        Task<ResultadoOperacion<bool>> EliminarAsync(int id);
    }
}
