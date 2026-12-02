using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TiendaVirtual.Api.Seguridad;
using TiendaVirtual.Dominio.Servicios.SoporteXqm;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.Sistema;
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

        /// <summary>Registro público (sin cuenta). Limitado por IP contra spam.</summary>
        [HttpPost]
        [AllowAnonymous]
        [EnableRateLimiting("contacto")]
        public async Task<ActionResult<ResultadoOperacion<ConstanciaLibroDto>>> Registrar(
            [FromBody] RegistrarLibroReclamacionDto dto)
        {
            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            var r = await _servicio.RegistrarAsync(dto, ip);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        // ──────────────── ADMIN ────────────────
        [HttpGet("admin")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<PaginacionRespuestaDto<LibroReclamacionListadoDto>>>> ListarAdmin(
            [FromQuery] string? busqueda = null,
            [FromQuery] string? estado = null,
            [FromQuery] string? tipo = null,
            [FromQuery] bool soloVencidos = false,
            [FromQuery] int pagina = 1,
            [FromQuery] int tamanioPagina = 20)
        {
            var r = await _servicio.ListarAdminAsync(busqueda, estado, tipo, soloVencidos, pagina, tamanioPagina);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("admin/resumen")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<LibroReclamacionResumenDto>>> ResumenAdmin()
        {
            var r = await _servicio.ResumenAdminAsync();
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("admin/{id:guid}")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<LibroReclamacionDetalleDto>>> DetalleAdmin(Guid id)
        {
            var r = await _servicio.ObtenerDetalleAdminAsync(id);
            return r.Exito ? Ok(r) : NotFound(r);
        }

        [HttpPost("admin/{id:guid}/responder")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<LibroReclamacionDetalleDto>>> Responder(
            Guid id, [FromBody] ResponderLibroReclamacionDto dto)
        {
            var adminId = User.ObtenerUsuarioId();
            if (adminId == null) return Unauthorized();
            var r = await _servicio.ResponderAsync(id, adminId.Value, dto);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        // ──────────────── VENDEDOR (solo lectura) ────────────────
        [HttpGet("vendedor")]
        [Authorize(Roles = "VENDEDOR")]
        public async Task<ActionResult<ResultadoOperacion<PaginacionRespuestaDto<LibroReclamacionListadoDto>>>> ListarVendedor(
            [FromQuery] string? estado = null,
            [FromQuery] int pagina = 1,
            [FromQuery] int tamanioPagina = 20)
        {
            var usuarioId = User.ObtenerUsuarioId();
            if (usuarioId == null) return Unauthorized();
            var r = await _servicio.ListarVendedorAsync(usuarioId.Value, estado, pagina, tamanioPagina);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("vendedor/{id:guid}")]
        [Authorize(Roles = "VENDEDOR")]
        public async Task<ActionResult<ResultadoOperacion<LibroReclamacionDetalleDto>>> DetalleVendedor(Guid id)
        {
            var usuarioId = User.ObtenerUsuarioId();
            if (usuarioId == null) return Unauthorized();
            var r = await _servicio.ObtenerDetalleVendedorAsync(usuarioId.Value, id);
            return r.Exito ? Ok(r) : NotFound(r);
        }
    }
}
