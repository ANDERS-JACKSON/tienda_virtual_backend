using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TiendaVirtual.Dominio.Servicios.CatalogoXqm;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.CatalogoXqm;

namespace TiendaVirtual.Api.Controllers.CatalogoXqm
{
    [ApiController]
    [Route("api/supervision-catalogo")]
    [Authorize(Roles = "ADMIN")]
    public class SupervisionCatalogoController : ControllerBase
    {
        private readonly ISupervisionCatalogoServicio _servicio;

        public SupervisionCatalogoController(ISupervisionCatalogoServicio servicio) => _servicio = servicio;

        [HttpGet("ofertas")]
        public async Task<ActionResult<ResultadoOperacion<List<OfertaAdminListadoDto>>>> Ofertas()
        {
            var r = await _servicio.ListarOfertasAsync();
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpPost("ofertas/{id:int}/activar")]
        public async Task<ActionResult<ResultadoOperacion<bool>>> ActivarOferta(int id)
        {
            var r = await _servicio.CambiarOfertaActivaAsync(id, true);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpPost("ofertas/{id:int}/desactivar")]
        public async Task<ActionResult<ResultadoOperacion<bool>>> DesactivarOferta(int id)
        {
            var r = await _servicio.CambiarOfertaActivaAsync(id, false);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpPost("productos")]
        public async Task<ActionResult<ResultadoOperacion<int>>> CrearProducto([FromBody] CrearProductoAdminDto dto)
        {
            var r = await _servicio.CrearProductoAsync(dto);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("inventario")]
        public async Task<ActionResult<ResultadoOperacion<List<InventarioAdminDto>>>> Inventario()
        {
            var r = await _servicio.ListarInventarioAsync();
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpPut("inventario/{varianteId:int}")]
        public async Task<ActionResult<ResultadoOperacion<InventarioAdminDto>>> Ajustar(int varianteId, [FromBody] AjustarInventarioDto dto)
        {
            var r = await _servicio.AjustarInventarioAsync(varianteId, dto);
            return r.Exito ? Ok(r) : BadRequest(r);
        }
    }
}
