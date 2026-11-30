using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TiendaVirtual.Dominio.Servicios.SoporteXqm;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.SoporteXqm;

namespace TiendaVirtual.Api.Controllers.SoporteXqm
{
    [ApiController]
    [Route("api/libro-reclamaciones")]
    public class LibroReclamacionController : ControllerBase
    {
        private readonly ILibroReclamacionServicio _servicio;

        public LibroReclamacionController(ILibroReclamacionServicio servicio)
        {
            _servicio = servicio;
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<ActionResult<ResultadoOperacion<ConstanciaLibroDto>>> Registrar(
            [FromBody] RegistrarLibroReclamacionDto dto)
        {
            var r = await _servicio.RegistrarAsync(dto);
            return r.Exito ? Ok(r) : BadRequest(r);
        }
    }
}
