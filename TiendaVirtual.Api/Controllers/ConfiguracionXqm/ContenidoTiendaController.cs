using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TiendaVirtual.Dominio.Servicios.ConfiguracionXqm;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.ConfiguracionXqm;

namespace TiendaVirtual.Api.Controllers.ConfiguracionXqm
{
    [ApiController]
    [Route("api/contenido-tienda")]
    public class ContenidoTiendaController : ControllerBase
    {
        private readonly IContenidoTiendaServicio _servicio;

        public ContenidoTiendaController(IContenidoTiendaServicio servicio) => _servicio = servicio;

        [HttpGet("paginas/footer")]
        [AllowAnonymous]
        public async Task<ActionResult<ResultadoOperacion<List<PaginaPublicaDto>>>> Footer()
        {
            var r = await _servicio.ListarFooterAsync();
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("paginas/slug/{slug}")]
        [AllowAnonymous]
        public async Task<ActionResult<ResultadoOperacion<PaginaPublicaDto>>> PorSlug(string slug)
        {
            var r = await _servicio.ObtenerPaginaPublicaAsync(slug);
            return r.Exito ? Ok(r) : NotFound(r);
        }

        [HttpGet("paginas")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<List<PaginaDto>>>> Paginas()
        {
            var r = await _servicio.ListarPaginasAsync();
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpPost("paginas")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<PaginaDto>>> CrearPagina([FromBody] GuardarPaginaDto dto)
        {
            var r = await _servicio.GuardarPaginaAsync(null, dto);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpPut("paginas/{id:int}")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<PaginaDto>>> ActualizarPagina(int id, [FromBody] GuardarPaginaDto dto)
        {
            var r = await _servicio.GuardarPaginaAsync(id, dto);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpDelete("paginas/{id:int}")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<bool>>> EliminarPagina(int id)
        {
            var r = await _servicio.EliminarPaginaAsync(id);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("menu")]
        [AllowAnonymous]
        public async Task<ActionResult<ResultadoOperacion<List<MenuItemDto>>>> MenuPublico()
        {
            var r = await _servicio.ListarMenuAsync(soloActivos: true);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("menu/admin")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<List<MenuItemDto>>>> MenuAdmin()
        {
            var r = await _servicio.ListarMenuAsync(soloActivos: false);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpPost("menu")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<MenuItemDto>>> CrearMenu([FromBody] GuardarMenuItemDto dto)
        {
            var r = await _servicio.GuardarMenuAsync(null, dto);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpPut("menu/{id:int}")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<MenuItemDto>>> ActualizarMenu(int id, [FromBody] GuardarMenuItemDto dto)
        {
            var r = await _servicio.GuardarMenuAsync(id, dto);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpDelete("menu/{id:int}")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<bool>>> EliminarMenu(int id)
        {
            var r = await _servicio.EliminarMenuAsync(id);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("preguntas")]
        [AllowAnonymous]
        public async Task<ActionResult<ResultadoOperacion<List<PreguntaFrecuenteDto>>>> PreguntasPublicas()
        {
            var r = await _servicio.ListarPreguntasAsync(soloActivas: true);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("preguntas/admin")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<List<PreguntaFrecuenteDto>>>> PreguntasAdmin()
        {
            var r = await _servicio.ListarPreguntasAsync(soloActivas: false);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpPost("preguntas")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<PreguntaFrecuenteDto>>> CrearPregunta([FromBody] GuardarPreguntaFrecuenteDto dto)
        {
            var r = await _servicio.GuardarPreguntaAsync(null, dto);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpPut("preguntas/{id:int}")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<PreguntaFrecuenteDto>>> ActualizarPregunta(int id, [FromBody] GuardarPreguntaFrecuenteDto dto)
        {
            var r = await _servicio.GuardarPreguntaAsync(id, dto);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpDelete("preguntas/{id:int}")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<bool>>> EliminarPregunta(int id)
        {
            var r = await _servicio.EliminarPreguntaAsync(id);
            return r.Exito ? Ok(r) : BadRequest(r);
        }
    }
}
