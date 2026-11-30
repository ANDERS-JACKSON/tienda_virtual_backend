using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.SoporteXqm;

namespace TiendaVirtual.Dominio.Servicios.SoporteXqm
{
    public interface ILibroReclamacionServicio
    {
        Task<ResultadoOperacion<ConstanciaLibroDto>> RegistrarAsync(RegistrarLibroReclamacionDto dto);
    }
}
