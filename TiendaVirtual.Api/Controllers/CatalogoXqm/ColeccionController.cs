using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TiendaVirtual.Dominio.Servicios.CatalogoXqm;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.CatalogoXqm;
using TiendaVirtual.Intercambio.Dto.Sistema;

namespace TiendaVirtual.Api.Controllers.CatalogoXqm
{
    [ApiController]
    [Route("api/[controller]")]
    public class ColeccionController : ControllerBase
    {
        private readonly IColeccionServicio _servicio;

        public ColeccionController(IColeccionServicio servicio) => _servicio = servicio;

        [HttpGet]
        [AllowAnonymous]
        public async Task<ActionResult<ResultadoOperacion<PaginacionRespuestaDto<ColeccionPublicaDto>>>> Listar(
            [FromQuery] int pagina = 1, [FromQuery] int tamanioPagina = 12)
        {
            var r = await _servicio.ListarPublicasAsync(pagina, tamanioPagina);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("{slug}")]
        [AllowAnonymous]
        public async Task<ActionResult<ResultadoOperacion<ColeccionDetalleDto>>> Obtener(
            string slug, [FromQuery] int pagina = 1, [FromQuery] int tamanioPagina = 12)
        {
            var r = await _servicio.ObtenerPorSlugAsync(slug, pagina, tamanioPagina);
            return r.Exito ? Ok(r) : NotFound(r);
        }

        [HttpGet("admin/lista")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<List<ColeccionAdminDto>>>> ListarAdmin()
        {
            var r = await _servicio.ListarAdminAsync();
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpPost]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<ColeccionAdminDto>>> Crear([FromBody] GuardarColeccionDto dto)
        {
            var r = await _servicio.GuardarAsync(dto, null);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpPut("{id:int}")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<ColeccionAdminDto>>> Actualizar(int id, [FromBody] GuardarColeccionDto dto)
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
