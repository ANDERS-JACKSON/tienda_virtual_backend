using System;
using System.Linq;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TiendaVirtual.Api.Servicios;
using TiendaVirtual.Dominio;
using TiendaVirtual.Dominio.Servicios.Sistema;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.Sistema;

namespace TiendaVirtual.Api.Controllers.Sistema
{
    [ApiController]
    [Route("api/media")]
    [Authorize]
    public class MediaController : ControllerBase
    {
        private readonly ICloudinaryFirmaService _cloudinary;
        private readonly IAlmacenMedia _almacen;
        private readonly TiendaVirtualDbContext _db;

        public MediaController(
            ICloudinaryFirmaService cloudinary,
            IAlmacenMedia almacen,
            TiendaVirtualDbContext db)
        {
            _cloudinary = cloudinary;
            _almacen = almacen;
            _db = db;
        }

        /// <summary>
        /// Recibe la imagen, la convierte a WebP en tres tamaños y devuelve la ruta a guardar.
        /// Documentos de identidad y comprobantes se guardan fuera de la carpeta pública.
        /// </summary>
        [HttpPost("imagen")]
        [EnableRateLimiting("media")]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public async Task<ActionResult<ResultadoOperacion<ArchivoGuardadoDto>>> SubirImagen(
            IFormFile? archivo,
            [FromForm] string? proposito,
            CancellationToken ct)
        {
            if (archivo == null || archivo.Length == 0)
                return BadRequest(ResultadoOperacion<ArchivoGuardadoDto>.SetError("Selecciona una imagen."));

            await using var stream = archivo.OpenReadStream();
            var r = await _almacen.GuardarImagenAsync(stream, proposito ?? "imagen", ct);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpPost("archivo")]
        [EnableRateLimiting("media")]
        [RequestSizeLimit(12 * 1024 * 1024)]
        public async Task<ActionResult<ResultadoOperacion<ArchivoGuardadoDto>>> SubirPdf(
            IFormFile? archivo,
            CancellationToken ct)
        {
            if (archivo == null || archivo.Length == 0)
                return BadRequest(ResultadoOperacion<ArchivoGuardadoDto>.SetError("Selecciona un PDF."));

            await using var stream = archivo.OpenReadStream();
            var r = await _almacen.GuardarPdfAsync(stream, ct);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        /// <summary>Sirve un JPEG privado solo con sesión. La ruta no es adivinable.</summary>
        [HttpGet("privado/{carpeta}/{archivo}")]
        public IActionResult VerPrivado(string carpeta, string archivo)
        {
            var fisico = _almacen.RutaFisicaPrivada(carpeta, archivo);
            if (fisico == null)
                return NotFound();

            return PhysicalFile(fisico, "image/jpeg");
        }

        /// <summary>
        /// Firma una subida a Cloudinary con carpeta según el tipo y el vendedor/cliente.
        /// Si Cloudinary:ApiSecret está vacío, responde { activo: false } y el folder
        /// para que el frontend intente el preset unsigned.
        /// </summary>
        [HttpPost("firma")]
        [EnableRateLimiting("media")]
        public ActionResult<ResultadoOperacion<FirmaSubidaMediaDto>> Firmar(
            [FromBody] SolicitarFirmaMediaDto? dto)
        {
            var roles = User.FindAll(ClaimTypes.Role).Select(c => c.Value);
            Guid? usuarioId = null;
            if (Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var uid))
                usuarioId = uid;

            int? vendedorId = null;
            if (usuarioId != null)
            {
                vendedorId = _db.Vendedores.AsNoTracking()
                    .Where(v => v.UsuarioId == usuarioId)
                    .Select(v => (int?)v.VendedorId)
                    .FirstOrDefault();
            }

            var r = _cloudinary.Firmar(dto?.Proposito, roles, usuarioId, vendedorId);
            return r.Exito ? Ok(r) : BadRequest(r);
        }
    }
}
