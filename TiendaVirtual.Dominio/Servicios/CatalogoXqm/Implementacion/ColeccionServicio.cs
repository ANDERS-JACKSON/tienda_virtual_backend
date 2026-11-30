using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;
using TiendaVirtual.Dominio.Modelo.CatalogoXqm;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.CatalogoXqm;
using TiendaVirtual.Intercambio.Dto.Sistema;

namespace TiendaVirtual.Dominio.Servicios.CatalogoXqm.Implementacion
{
    public class ColeccionServicio : IColeccionServicio
    {
        private readonly TiendaVirtualDbContext _context;
        private readonly ICatalogoServicio _catalogo;
        private readonly ILogger<ColeccionServicio> _logger;

        public ColeccionServicio(
            TiendaVirtualDbContext context,
            ICatalogoServicio catalogo,
            ILogger<ColeccionServicio> logger)
        {
            _context = context;
            _catalogo = catalogo;
            _logger = logger;
        }

        public async Task<ResultadoOperacion<PaginacionRespuestaDto<ColeccionPublicaDto>>> ListarPublicasAsync(
            int pagina, int tamanioPagina)
        {
            try
            {
                pagina = Math.Max(1, pagina);
                tamanioPagina = Math.Clamp(tamanioPagina, 1, 24);
                var query = _context.Colecciones.AsNoTracking().Where(c => c.Activa);
                var total = await query.CountAsync();
                var items = await query
                    .OrderBy(c => c.Orden).ThenBy(c => c.Nombre)
                    .Skip((pagina - 1) * tamanioPagina)
                    .Take(tamanioPagina)
                    .Select(c => new ColeccionPublicaDto
                    {
                        ColeccionId = c.ColeccionId,
                        Nombre = c.Nombre,
                        Slug = c.Slug,
                        Descripcion = c.Descripcion,
                        ImagenUrl = c.ImagenUrl,
                        Orden = c.Orden,
                        MetaTitulo = c.MetaTitulo,
                        MetaDescripcion = c.MetaDescripcion,
                        TotalProductos = c.Productos.Count()
                    })
                    .ToListAsync();

                return ResultadoOperacion<PaginacionRespuestaDto<ColeccionPublicaDto>>.SetExito(new PaginacionRespuestaDto<ColeccionPublicaDto>
                {
                    Items = items,
                    Pagina = pagina,
                    TamanioPagina = tamanioPagina,
                    TotalRegistros = total,
                    HayMas = pagina * tamanioPagina < total
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error listando colecciones.");
                return ResultadoOperacion<PaginacionRespuestaDto<ColeccionPublicaDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<ColeccionDetalleDto>> ObtenerPorSlugAsync(
            string slug, int pagina, int tamanioPagina)
        {
            try
            {
                var coleccion = await _context.Colecciones.AsNoTracking()
                    .Where(c => c.Activa && c.Slug == slug)
                    .Select(c => new ColeccionPublicaDto
                    {
                        ColeccionId = c.ColeccionId,
                        Nombre = c.Nombre,
                        Slug = c.Slug,
                        Descripcion = c.Descripcion,
                        ImagenUrl = c.ImagenUrl,
                        Orden = c.Orden,
                        MetaTitulo = c.MetaTitulo,
                        MetaDescripcion = c.MetaDescripcion,
                        TotalProductos = c.Productos.Count()
                    })
                    .FirstOrDefaultAsync();

                if (coleccion == null)
                    return ResultadoOperacion<ColeccionDetalleDto>.SetError("Colección no encontrada.");

                var productos = await _catalogo.ListarAsync(new FiltrosCatalogoDto
                {
                    ColeccionId = coleccion.ColeccionId,
                    Pagina = pagina,
                    TamanioPagina = tamanioPagina
                });
                if (!productos.Exito || productos.Datos == null)
                    return ResultadoOperacion<ColeccionDetalleDto>.SetError(productos.Mensaje ?? "No se pudieron cargar los productos.");

                return ResultadoOperacion<ColeccionDetalleDto>.SetExito(new ColeccionDetalleDto
                {
                    Coleccion = coleccion,
                    Productos = productos.Datos
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error abriendo la colección {Slug}.", slug);
                return ResultadoOperacion<ColeccionDetalleDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<List<ColeccionAdminDto>>> ListarAdminAsync()
        {
            try
            {
                var items = await _context.Colecciones.AsNoTracking()
                    .OrderBy(c => c.Orden).ThenBy(c => c.Nombre)
                    .Select(c => new ColeccionAdminDto
                    {
                        ColeccionId = c.ColeccionId,
                        Nombre = c.Nombre,
                        Slug = c.Slug,
                        Descripcion = c.Descripcion,
                        ImagenUrl = c.ImagenUrl,
                        Orden = c.Orden,
                        Activa = c.Activa,
                        MetaTitulo = c.MetaTitulo,
                        MetaDescripcion = c.MetaDescripcion,
                        TotalProductos = c.Productos.Count(),
                        ProductoIds = c.Productos.OrderBy(p => p.Orden).Select(p => p.ProductoId).ToList()
                    })
                    .ToListAsync();
                return ResultadoOperacion<List<ColeccionAdminDto>>.SetExito(items);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error listando colecciones de admin.");
                return ResultadoOperacion<List<ColeccionAdminDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<ColeccionAdminDto>> GuardarAsync(GuardarColeccionDto dto, int? id)
        {
            try
            {
                var coleccion = id == null
                    ? new Coleccion { FechaCreacion = DateTime.UtcNow }
                    : await _context.Colecciones.FirstOrDefaultAsync(c => c.ColeccionId == id);
                if (coleccion == null)
                    return ResultadoOperacion<ColeccionAdminDto>.SetError("Colección no encontrada.");

                var slug = string.IsNullOrWhiteSpace(dto.Slug) ? SlugDe(dto.Nombre) : SlugDe(dto.Slug);
                var ocupado = await _context.Colecciones.AnyAsync(c => c.Slug == slug && c.ColeccionId != coleccion.ColeccionId);
                if (ocupado)
                    return ResultadoOperacion<ColeccionAdminDto>.SetError("Ese slug ya está en uso.");

                coleccion.Nombre = dto.Nombre.Trim();
                coleccion.Slug = slug;
                coleccion.Descripcion = dto.Descripcion;
                coleccion.Orden = dto.Orden;
                coleccion.Activa = dto.Activa;
                coleccion.ImagenUrl = string.IsNullOrWhiteSpace(dto.ImagenUrl) ? null : dto.ImagenUrl.Trim();
                coleccion.MetaTitulo = dto.MetaTitulo;
                coleccion.MetaDescripcion = dto.MetaDescripcion;
                if (id == null) _context.Colecciones.Add(coleccion);
                await _context.SaveChangesAsync();

                var ids = dto.ProductoIds.Distinct().ToList();
                var validos = await _context.Productos.Where(p => ids.Contains(p.ProductoId)).Select(p => p.ProductoId).ToListAsync();
                var actuales = await _context.ColeccionProductos.Where(cp => cp.ColeccionId == coleccion.ColeccionId).ToListAsync();
                _context.ColeccionProductos.RemoveRange(actuales);
                var orden = 1;
                foreach (var productoId in ids.Where(validos.Contains))
                {
                    _context.ColeccionProductos.Add(new ColeccionProducto
                    {
                        ColeccionId = coleccion.ColeccionId,
                        ProductoId = productoId,
                        Orden = orden++
                    });
                }
                await _context.SaveChangesAsync();

                return ResultadoOperacion<ColeccionAdminDto>.SetExito(new ColeccionAdminDto
                {
                    ColeccionId = coleccion.ColeccionId,
                    Nombre = coleccion.Nombre,
                    Slug = coleccion.Slug,
                    Descripcion = coleccion.Descripcion,
                    Orden = coleccion.Orden,
                    Activa = coleccion.Activa,
                    ImagenUrl = coleccion.ImagenUrl,
                    MetaTitulo = coleccion.MetaTitulo,
                    MetaDescripcion = coleccion.MetaDescripcion,
                    TotalProductos = validos.Count,
                    ProductoIds = ids.Where(validos.Contains).ToList()
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error guardando la colección.");
                return ResultadoOperacion<ColeccionAdminDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<bool>> EliminarAsync(int id)
        {
            try
            {
                var coleccion = await _context.Colecciones.FirstOrDefaultAsync(c => c.ColeccionId == id);
                if (coleccion == null) return ResultadoOperacion<bool>.SetError("Colección no encontrada.");
                _context.Colecciones.Remove(coleccion);
                await _context.SaveChangesAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando la colección {Id}.", id);
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        private static string SlugDe(string texto)
        {
            var normalizado = texto.Trim().ToLowerInvariant()
                .Replace('á', 'a').Replace('é', 'e').Replace('í', 'i').Replace('ó', 'o').Replace('ú', 'u').Replace('ñ', 'n');
            return Regex.Replace(normalizado, "[^a-z0-9]+", "-").Trim('-');
        }
    }
}
