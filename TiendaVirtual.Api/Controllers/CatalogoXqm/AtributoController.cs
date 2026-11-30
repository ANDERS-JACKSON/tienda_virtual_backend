using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TiendaVirtual.Dominio.Servicios.CatalogoXqm;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.CatalogoXqm;

namespace TiendaVirtual.Api.Controllers.CatalogoXqm
{
    [ApiController]
    [Route("api/[controller]")]
    public class AtributoController : ControllerBase
    {
        private readonly IAtributoServicio _servicio;

        public AtributoController(IAtributoServicio servicio) => _servicio = servicio;

        [HttpGet]
        [AllowAnonymous]
        public async Task<ActionResult<ResultadoOperacion<List<AtributoDto>>>> Listar()
        {
            var r = await _servicio.ListarPublicosAsync();
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("para-categoria/{id:int}")]
        [AllowAnonymous]
        public async Task<ActionResult<ResultadoOperacion<List<AtributoDto>>>> ParaCategoria(int id)
        {
            var r = await _servicio.ListarParaCategoriaAsync(id);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("admin")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<List<AtributoDto>>>> ListarAdmin()
        {
            var r = await _servicio.ListarAdminAsync();
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("admin/{id:int}")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<AtributoDto>>> ObtenerAdmin(int id)
        {
            var r = await _servicio.ObtenerAdminAsync(id);
            return r.Exito ? Ok(r) : NotFound(r);
        }

        [HttpPost]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<AtributoDto>>> Crear([FromBody] GuardarAtributoDto dto)
        {
            var r = await _servicio.GuardarAsync(dto, null);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpPut("{id:int}")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<AtributoDto>>> Actualizar(int id, [FromBody] GuardarAtributoDto dto)
        {
            var r = await _servicio.GuardarAsync(dto, id);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpDelete("{id:int}")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<bool>>> Eliminar(int id)
        {
            var r = await _servicio.EliminarAsync(id);
            return r.Exito ? Ok(r) : BadRequest(r);
        }
    }
}
