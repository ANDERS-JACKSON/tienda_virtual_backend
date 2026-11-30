using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TiendaVirtual.Dominio.Servicios.VentaXqm;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.VentaXqm;

namespace TiendaVirtual.Api.Controllers.VentaXqm
{
    [ApiController]
    [Route("api/[controller]")]
    public class ZonaEnvioController : ControllerBase
    {
        private readonly IZonaEnvioServicio _servicio;

        public ZonaEnvioController(IZonaEnvioServicio servicio) => _servicio = servicio;

        [HttpGet("tarifa")]
        [AllowAnonymous]
        public async Task<ActionResult<ResultadoOperacion<TarifaEnvioPublicaDto>>> Tarifa(
            [FromQuery] string? departamento,
            [FromQuery] string? provincia,
            [FromQuery] string? distrito,
            [FromQuery] int metodoEnvioId)
        {
            if (metodoEnvioId <= 0)
                return BadRequest(ResultadoOperacion<TarifaEnvioPublicaDto>.SetError("El método de envío es obligatorio."));
            var r = await _servicio.ObtenerTarifaAsync(departamento, provincia, distrito, metodoEnvioId);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("admin")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<List<ZonaEnvioDto>>>> ListarAdmin()
        {
            var r = await _servicio.ListarAdminAsync();
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpPost]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<ZonaEnvioDto>>> Crear([FromBody] GuardarZonaEnvioDto dto)
        {
            var r = await _servicio.GuardarAsync(dto, null);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpPut("{id:int}")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<ZonaEnvioDto>>> Actualizar(
            int id, [FromBody] GuardarZonaEnvioDto dto)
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
