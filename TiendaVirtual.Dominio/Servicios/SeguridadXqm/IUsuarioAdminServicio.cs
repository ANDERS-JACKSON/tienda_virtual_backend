using System.Threading.Tasks;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.SeguridadXqm;
using TiendaVirtual.Intercambio.Dto.Sistema;

namespace TiendaVirtual.Dominio.Servicios.SeguridadXqm
{
    public interface IUsuarioAdminServicio
    {
        Task<ResultadoOperacion<PaginacionRespuestaDto<UsuarioAdminListadoDto>>> ListarAsync(
            string? busqueda, int? rolId, string? estado, int pagina, int tamanioPagina);
        Task<ResultadoOperacion<UsuarioAdminDetalleDto>> ObtenerDetalleAsync(Guid usuarioId);
        Task<ResultadoOperacion<UsuarioAdminDetalleDto>> CrearAsync(CrearUsuarioAdminDto dto, Guid adminActualId);
        Task<ResultadoOperacion<bool>> ActivarAsync(Guid usuarioId, Guid adminActualId, string? codigoVerificacion);
        Task<ResultadoOperacion<bool>> DesactivarAsync(Guid usuarioId, Guid adminActualId);
        Task<ResultadoOperacion<bool>> AsignarRolAsync(Guid usuarioId, int rolId, Guid adminActualId, string? codigoVerificacion);
        Task<ResultadoOperacion<bool>> QuitarRolAsync(Guid usuarioId, int rolId, Guid adminActualId);
        Task<ResultadoOperacion<bool>> ResetearClaveAsync(Guid usuarioId, Guid adminActualId, string? codigoVerificacion);
        Task<ResultadoOperacion<List<RolDto>>> ListarRolesAsync();
    }
}
