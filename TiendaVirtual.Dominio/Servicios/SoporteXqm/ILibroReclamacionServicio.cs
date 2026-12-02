using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.Sistema;
using TiendaVirtual.Intercambio.Dto.SoporteXqm;

namespace TiendaVirtual.Dominio.Servicios.SoporteXqm
{
    public interface ILibroReclamacionServicio
    {
        Task<ResultadoOperacion<ConstanciaLibroDto>> RegistrarAsync(RegistrarLibroReclamacionDto dto, string? direccionIp = null);

        // Administración (plataforma)
        Task<ResultadoOperacion<PaginacionRespuestaDto<LibroReclamacionListadoDto>>> ListarAdminAsync(
            string? busqueda, string? estado, string? tipo, bool soloVencidos, int pagina, int tamanioPagina);
        Task<ResultadoOperacion<LibroReclamacionResumenDto>> ResumenAdminAsync();
        Task<ResultadoOperacion<LibroReclamacionDetalleDto>> ObtenerDetalleAdminAsync(Guid id);
        Task<ResultadoOperacion<LibroReclamacionDetalleDto>> ResponderAsync(Guid id, Guid adminId, ResponderLibroReclamacionDto dto);

        // Vendedor: solo lectura de las hojas vinculadas a su tienda.
        Task<ResultadoOperacion<PaginacionRespuestaDto<LibroReclamacionListadoDto>>> ListarVendedorAsync(
            Guid usuarioVendedorId, string? estado, int pagina, int tamanioPagina);
        Task<ResultadoOperacion<LibroReclamacionDetalleDto>> ObtenerDetalleVendedorAsync(Guid usuarioVendedorId, Guid id);
    }
}
