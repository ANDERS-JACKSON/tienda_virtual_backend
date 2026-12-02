using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TiendaVirtual.Dominio;
using TiendaVirtual.Dominio.Modelo.VentaXqm;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.VentaXqm;

namespace TiendaVirtual.Api.Controllers.VentaXqm
{
    [ApiController]
    [Route("api/[controller]")]
    public class PuntoRecojoController : ControllerBase
    {
        private readonly TiendaVirtualDbContext _context;

        public PuntoRecojoController(TiendaVirtualDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<ActionResult<ResultadoOperacion<List<PuntoRecojoDto>>>> Listar()
        {
            var puntos = await _context.PuntosRecojo.AsNoTracking()
                .Where(p => p.Activo)
                .OrderBy(p => p.Orden)
                .ThenBy(p => p.Nombre)
                .ToListAsync();

            return Ok(ResultadoOperacion<List<PuntoRecojoDto>>.SetExito(puntos.Select(Mapear).ToList()));
        }

        [HttpGet("admin")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<List<PuntoRecojoDto>>>> ListarAdmin()
        {
            var puntos = await _context.PuntosRecojo.AsNoTracking()
                .OrderBy(p => p.Orden)
                .ThenBy(p => p.Nombre)
                .ToListAsync();

            return Ok(ResultadoOperacion<List<PuntoRecojoDto>>.SetExito(puntos.Select(Mapear).ToList()));
        }

        [HttpPost]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<PuntoRecojoDto>>> Crear([FromBody] GuardarPuntoRecojoDto dto)
        {
            var error = Validar(dto) ?? await ResolverUbigeoAsync(dto);
            if (error != null)
                return BadRequest(ResultadoOperacion<PuntoRecojoDto>.SetError(error));

            var now = DateTime.UtcNow;
            var entidad = new PuntoRecojo { FechaCreacion = now, FechaActualizacion = now };
            Aplicar(entidad, dto);
            _context.PuntosRecojo.Add(entidad);
            await _context.SaveChangesAsync();
            return Ok(ResultadoOperacion<PuntoRecojoDto>.SetExito(Mapear(entidad)));
        }

        [HttpPut("{id:int}")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<PuntoRecojoDto>>> Actualizar(
            int id, [FromBody] GuardarPuntoRecojoDto dto)
        {
            var error = Validar(dto) ?? await ResolverUbigeoAsync(dto);
            if (error != null)
                return BadRequest(ResultadoOperacion<PuntoRecojoDto>.SetError(error));

            var entidad = await _context.PuntosRecojo.FirstOrDefaultAsync(p => p.PuntoRecojoId == id);
            if (entidad == null)
                return NotFound(ResultadoOperacion<PuntoRecojoDto>.SetError("Punto de recojo no encontrado."));

            Aplicar(entidad, dto);
            entidad.FechaActualizacion = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return Ok(ResultadoOperacion<PuntoRecojoDto>.SetExito(Mapear(entidad)));
        }

        [HttpDelete("{id:int}")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ActionResult<ResultadoOperacion<bool>>> Eliminar(int id)
        {
            var entidad = await _context.PuntosRecojo.FirstOrDefaultAsync(p => p.PuntoRecojoId == id);
            if (entidad == null)
                return NotFound(ResultadoOperacion<bool>.SetError("Punto de recojo no encontrado."));

            var enUso = await _context.Ordenes.AnyAsync(o => o.PuntoRecojoId == id);
            if (enUso)
                return BadRequest(ResultadoOperacion<bool>.SetError(
                    "No se puede eliminar: hay órdenes que usan este punto de recojo."));

            _context.PuntosRecojo.Remove(entidad);
            await _context.SaveChangesAsync();
            return Ok(ResultadoOperacion<bool>.SetExito(true));
        }

        private static string? Validar(GuardarPuntoRecojoDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Nombre))
                return "El nombre es obligatorio.";
            if (string.IsNullOrWhiteSpace(dto.Direccion))
                return "La dirección es obligatoria.";
            // Se muestra como enlace a los clientes: solo https absoluto.
            if (!string.IsNullOrWhiteSpace(dto.UrlMapa)
                && !(dto.UrlMapa.Trim().StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                     && TiendaVirtual.Dominio.Utilidad.EnlaceSeguro.EsValido(dto.UrlMapa)))
                return "El enlace del mapa debe ser una URL https:// (por ejemplo, de Google Maps).";
            return null;
        }

        /// <summary>
        /// Toma el código de distrito como fuente de verdad: valida que exista y
        /// completa departamento/provincia (códigos y nombres) desde el catálogo.
        /// </summary>
        private async Task<string?> ResolverUbigeoAsync(GuardarPuntoRecojoDto dto)
        {
            var codigo = dto.UbigeoDistrito?.Trim();
            if (string.IsNullOrEmpty(codigo)) return "Selecciona el departamento, la provincia y el distrito.";
            var u = await _context.Distritos.AsNoTracking()
                .Where(d => d.DistritoId == codigo)
                .Select(d => new
                {
                    d.DistritoId, Distrito = d.Nombre,
                    d.ProvinciaId, Provincia = d.Provincia.Nombre,
                    d.Provincia.DepartamentoId, Departamento = d.Provincia.Departamento.Nombre,
                })
                .FirstOrDefaultAsync();
            if (u == null) return "El distrito seleccionado no existe.";
            dto.UbigeoDistrito = u.DistritoId;
            dto.UbigeoProvincia = u.ProvinciaId;
            dto.UbigeoDepartamento = u.DepartamentoId;
            dto.Distrito = u.Distrito;
            dto.Provincia = u.Provincia;
            dto.Departamento = u.Departamento;
            return null;
        }

        private static void Aplicar(PuntoRecojo entidad, GuardarPuntoRecojoDto dto)
        {
            entidad.Nombre = dto.Nombre.Trim();
            entidad.Horario = Normalizar(dto.Horario, 200);
            entidad.Direccion = dto.Direccion.Trim();
            entidad.Referencia = Normalizar(dto.Referencia, 300);
            entidad.Telefono = Normalizar(dto.Telefono, 20);
            entidad.UrlMapa = Normalizar(dto.UrlMapa, 500);
            entidad.UbigeoDepartamento = Normalizar(dto.UbigeoDepartamento, 2);
            entidad.UbigeoProvincia = Normalizar(dto.UbigeoProvincia, 4);
            entidad.UbigeoDistrito = Normalizar(dto.UbigeoDistrito, 6);
            entidad.Departamento = Normalizar(dto.Departamento, 100);
            entidad.Provincia = Normalizar(dto.Provincia, 100);
            entidad.Distrito = Normalizar(dto.Distrito, 100);
            entidad.Activo = dto.Activo;
            entidad.Orden = dto.Orden;
        }

        private static string? Normalizar(string? valor, int max)
        {
            if (string.IsNullOrWhiteSpace(valor)) return null;
            var t = valor.Trim();
            return t.Length <= max ? t : t[..max];
        }

        private static PuntoRecojoDto Mapear(PuntoRecojo p) => new()
        {
            PuntoRecojoId = p.PuntoRecojoId,
            Nombre = p.Nombre,
            Horario = p.Horario,
            Direccion = p.Direccion,
            Referencia = p.Referencia,
            Telefono = p.Telefono,
            UrlMapa = p.UrlMapa,
            UbigeoDepartamento = p.UbigeoDepartamento,
            UbigeoProvincia = p.UbigeoProvincia,
            UbigeoDistrito = p.UbigeoDistrito,
            Departamento = p.Departamento,
            Provincia = p.Provincia,
            Distrito = p.Distrito,
            Activo = p.Activo,
            Orden = p.Orden
        };
    }
}
