using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TiendaVirtual.Dominio.Servicios.CatalogoXqm;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.CatalogoXqm;
using TiendaVirtual.Intercambio.Dto.Sistema;
using TiendaVirtual.Intercambio.Dto.VendedorXqm;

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
        public async Task<ActionResult<ResultadoOperacion<PaginacionRespuestaDto<OfertaAdminListadoDto>>>> Ofertas(
            [FromQuery] string? busqueda = null,
            [FromQuery] string? estado = null,
            [FromQuery] int pagina = 1,
            [FromQuery] int tamanioPagina = 20)
        {
            var r = await _servicio.ListarOfertasAsync(busqueda, estado, pagina, tamanioPagina);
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

        [HttpGet("tiendas/{vendedorId:int}/elegibilidad-producto")]
        public async Task<ActionResult<ResultadoOperacion<ElegibilidadCreacionProductoDto>>> ElegibilidadProducto(int vendedorId)
        {
            var r = await _servicio.ObtenerElegibilidadCreacionProductoAsync(vendedorId);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("inventario")]
        public async Task<ActionResult<ResultadoOperacion<PaginacionRespuestaDto<InventarioAdminDto>>>> Inventario(
            [FromQuery] string? busqueda = null,
            [FromQuery] bool soloStockBajo = false,
            [FromQuery] int pagina = 1,
            [FromQuery] int tamanioPagina = 20)
        {
            var r = await _servicio.ListarInventarioAsync(busqueda, soloStockBajo, pagina, tamanioPagina);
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
