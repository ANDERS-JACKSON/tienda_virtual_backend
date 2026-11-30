using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Extensiones.CatalogoXqm;
using TiendaVirtual.Dominio.Modelo.CatalogoXqm;
using TiendaVirtual.Dominio.Utilidad;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.CatalogoXqm;

namespace TiendaVirtual.Dominio.Servicios.CatalogoXqm.Implementacion
{
    public class CategoriaServicio : ICategoriaServicio
    {
        protected readonly TiendaVirtualDbContext _context;
        private readonly ILogger<CategoriaServicio> _logger;

        public CategoriaServicio(TiendaVirtualDbContext context, ILogger<CategoriaServicio> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<ResultadoOperacion<List<CategoriaDto>>> ListarAsync(bool soloActivas = true)
        {
            try
            {
                var query = _context.Categorias.AsNoTracking();
                if (soloActivas) query = query.Where(c => c.Activa);

                var categorias = await query.OrderBy(c => c.Orden).ThenBy(c => c.Nombre).ToListAsync();
                var conteos = await _context.Productos
                    .Where(p => p.Estado == TipoEstadoProducto.Activo)
                    .GroupBy(p => p.CategoriaId)
                    .Select(g => new { CategoriaId = g.Key, Total = g.Count() })
                    .ToDictionaryAsync(x => x.CategoriaId, x => x.Total);
                var atributoIds = await ObtenerAtributoIdsPorCategoriaAsync();

                var dtos = categorias.Select(c => c.ToDto(
                    conteos.GetValueOrDefault(c.CategoriaId, 0),
                    atributoIds.GetValueOrDefault(c.CategoriaId))).ToList();
                return ResultadoOperacion<List<CategoriaDto>>.SetExito(dtos);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en CategoriaServicio.");
                 return ResultadoOperacion<List<CategoriaDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<List<CategoriaArbolDto>>> ObtenerArbolAsync(bool soloActivas = true)
        {
            try
            {
                var query = _context.Categorias.AsNoTracking();
                if (soloActivas) query = query.Where(c => c.Activa);

                if (soloActivas) query = query.Where(c => c.MostrarEnMenu);

                var todas = await query
                    .OrderBy(c => c.Orden).ThenBy(c => c.Nombre)
                    .ToListAsync();

                var conteos = await _context.Productos
                    .Where(p => p.Estado == TipoEstadoProducto.Activo)
                    .GroupBy(p => p.CategoriaId)
                    .Select(g => new { CategoriaId = g.Key, Total = g.Count() })
                    .ToDictionaryAsync(x => x.CategoriaId, x => x.Total);

                var nodos = todas.ToDictionary(c => c.CategoriaId,
                    c => c.ToArbolDto(conteos.GetValueOrDefault(c.CategoriaId, 0)));

                var raices = new List<CategoriaArbolDto>();
                foreach (var c in todas)
                {
                    var nodo = nodos[c.CategoriaId];
                    if (c.CategoriaPadreId == null)
                        raices.Add(nodo);
                    else if (nodos.TryGetValue(c.CategoriaPadreId.Value, out var padre))
                        padre.Subcategorias.Add(nodo);
                }

                return ResultadoOperacion<List<CategoriaArbolDto>>.SetExito(raices);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en CategoriaServicio.");
                 return ResultadoOperacion<List<CategoriaArbolDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<CategoriaDto>> ObtenerPorIdAsync(int id)
        {
            try
            {
                var c = await _context.Categorias.AsNoTracking()
                    .Include(x => x.AtributosFiltro)
                    .FirstOrDefaultAsync(x => x.CategoriaId == id);
                if (c == null) return ResultadoOperacion<CategoriaDto>.SetError("Categoría no encontrada.");
                var total = await _context.Productos.CountAsync(p =>
                    p.CategoriaId == id && p.Estado == TipoEstadoProducto.Activo);
                return ResultadoOperacion<CategoriaDto>.SetExito(c.ToDto(total));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en CategoriaServicio.");
                return ResultadoOperacion<CategoriaDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<CategoriaDto>> CrearAsync(CrearCategoriaDto dto)
        {
            try
            {
                if (dto == null) return ResultadoOperacion<CategoriaDto>.SetError("El DTO es nulo.");

                if (dto.CategoriaPadreId.HasValue)
                {
                    var errorPadre = await ValidarCategoriaPadreAsync(dto.CategoriaPadreId.Value, null);
                    if (errorPadre != null)
                        return ResultadoOperacion<CategoriaDto>.SetError(errorPadre);
                }

                if (!IdentificadorMedia.EsValidoOVacio(dto.ImagenUrl))
                    return ResultadoOperacion<CategoriaDto>.SetError(IdentificadorMedia.MensajeError);

                var slug = await ResolverSlugAsync(dto.Slug, dto.Nombre, dto.CategoriaPadreId, null);

                var categoria = new Categoria
                {
                    CategoriaPadreId = dto.CategoriaPadreId,
                    Nombre = dto.Nombre.Trim(),
                    Slug = slug,
                    Descripcion = dto.Descripcion,
                    ImagenUrl = dto.ImagenUrl,
                    TextoAlt = NormalizarTextoAlt(dto.TextoAlt),
                    Orden = dto.Orden,
                    Activa = true,
                    MostrarEnMenu = dto.MostrarEnMenu,
                    MetaTitulo = dto.MetaTitulo,
                    MetaDescripcion = dto.MetaDescripcion
                };
                await AsignarRutaAsync(categoria);

                _context.Categorias.Add(categoria);
                await _context.SaveChangesAsync();
                var atributoIds = await SincronizarAtributosAsync(categoria.CategoriaId, dto.AtributoIds);
                return ResultadoOperacion<CategoriaDto>.SetExito(
                    categoria.ToDto(0, atributoIds));
            }
            catch (InvalidOperationException ex)
            {
                return ResultadoOperacion<CategoriaDto>.SetError(ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en CategoriaServicio.");
                return ResultadoOperacion<CategoriaDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<CategoriaDto>> ActualizarAsync(int id, ActualizarCategoriaDto dto)
        {
            try
            {
                var c = await _context.Categorias.FirstOrDefaultAsync(x => x.CategoriaId == id);
                if (c == null) return ResultadoOperacion<CategoriaDto>.SetError("Categoría no encontrada.");

                if (dto.CategoriaPadreId.HasValue)
                {
                    var errorPadre = await ValidarCategoriaPadreAsync(dto.CategoriaPadreId.Value, id);
                    if (errorPadre != null)
                        return ResultadoOperacion<CategoriaDto>.SetError(errorPadre);
                }

                if (!IdentificadorMedia.EsValidoOVacio(dto.ImagenUrl))
                    return ResultadoOperacion<CategoriaDto>.SetError(IdentificadorMedia.MensajeError);

                var nuevoSlug = await ResolverSlugAsync(dto.Slug, dto.Nombre, dto.CategoriaPadreId, id);

                c.CategoriaPadreId = dto.CategoriaPadreId;
                c.Nombre = dto.Nombre.Trim();
                c.Slug = nuevoSlug;
                c.Descripcion = dto.Descripcion;
                c.ImagenUrl = dto.ImagenUrl;
                c.TextoAlt = NormalizarTextoAlt(dto.TextoAlt);
                c.Orden = dto.Orden;
                c.Activa = dto.Activa;
                c.MostrarEnMenu = dto.MostrarEnMenu;
                c.MetaTitulo = dto.MetaTitulo;
                c.MetaDescripcion = dto.MetaDescripcion;
                await AsignarRutaAsync(c);
                await ActualizarRutasHijasAsync(c);

                await _context.SaveChangesAsync();
                var atributoIds = await SincronizarAtributosAsync(c.CategoriaId, dto.AtributoIds);
                return ResultadoOperacion<CategoriaDto>.SetExito(c.ToDto(0, atributoIds));
            }
            catch (InvalidOperationException ex)
            {
                return ResultadoOperacion<CategoriaDto>.SetError(ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en CategoriaServicio.");
                return ResultadoOperacion<CategoriaDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<bool>> DesactivarAsync(int id)
        {
            try
            {
                var c = await _context.Categorias.FirstOrDefaultAsync(x => x.CategoriaId == id);
                if (c == null) return ResultadoOperacion<bool>.SetError("Categoría no encontrada.");

                var tieneProductosActivos = await _context.Productos.AnyAsync(p =>
                    p.CategoriaId == id && p.Estado == TipoEstadoProducto.Activo);
                if (tieneProductosActivos)
                    return ResultadoOperacion<bool>.SetError(
                        "No se puede desactivar: hay productos activos en esta categoría.");

                c.Activa = false;
                await _context.SaveChangesAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en CategoriaServicio.");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<bool>> ActivarAsync(int id)
        {
            try
            {
                var c = await _context.Categorias.FirstOrDefaultAsync(x => x.CategoriaId == id);
                if (c == null) return ResultadoOperacion<bool>.SetError("Categoría no encontrada.");

                if (c.CategoriaPadreId.HasValue)
                {
                    var padre = await _context.Categorias.AsNoTracking()
                        .FirstOrDefaultAsync(x => x.CategoriaId == c.CategoriaPadreId.Value);
                    if (padre == null)
                        return ResultadoOperacion<bool>.SetError("La categoría padre no existe.");
                    if (!padre.Activa)
                        return ResultadoOperacion<bool>.SetError(
                            "No se puede activar: la categoría padre está inactiva. Actívala primero.");
                }

                c.Activa = true;
                await _context.SaveChangesAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en CategoriaServicio.");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        private async Task<List<int>> SincronizarAtributosAsync(int categoriaId, List<int>? atributoIds)
        {
            var ids = (atributoIds ?? new List<int>()).Where(id => id > 0).Distinct().ToList();
            var validos = ids.Count == 0
                ? new List<int>()
                : await _context.Atributos.Where(a => ids.Contains(a.AtributoId))
                    .Select(a => a.AtributoId)
                    .ToListAsync();
            validos = ids.Where(validos.Contains).ToList();

            var actuales = await _context.CategoriaAtributos
                .Where(ca => ca.CategoriaId == categoriaId)
                .ToListAsync();
            _context.CategoriaAtributos.RemoveRange(actuales);
            foreach (var atributoId in validos)
            {
                _context.CategoriaAtributos.Add(new CategoriaAtributo
                {
                    CategoriaId = categoriaId,
                    AtributoId = atributoId
                });
            }
            await _context.SaveChangesAsync();
            return validos;
        }

        private async Task<Dictionary<int, List<int>>> ObtenerAtributoIdsPorCategoriaAsync()
        {
            var filas = await _context.CategoriaAtributos.AsNoTracking()
                .Select(ca => new { ca.CategoriaId, ca.AtributoId })
                .ToListAsync();
            return filas
                .GroupBy(f => f.CategoriaId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.AtributoId).ToList());
        }

        private static string? NormalizarTextoAlt(string? texto)
        {
            var t = texto?.Trim();
            if (string.IsNullOrEmpty(t)) return null;
            return t.Length <= 250 ? t : t[..250];
        }

        private async Task<string?> ValidarCategoriaPadreAsync(int categoriaPadreId, int? categoriaIdExcluir)
        {
            if (categoriaIdExcluir.HasValue && categoriaPadreId == categoriaIdExcluir.Value)
                return "Una categoría no puede ser padre de sí misma.";

            var padre = await _context.Categorias.AsNoTracking()
                .FirstOrDefaultAsync(c => c.CategoriaId == categoriaPadreId);
            if (padre == null)
                return "La categoría padre no existe.";
            if (!padre.Activa)
                return "La categoría padre está inactiva.";
            if (padre.Nivel >= 3)
                return "Solo se permiten 3 niveles. Ej. Tejidos › Chompas › Infantil.";

            if (categoriaIdExcluir.HasValue)
            {
                var descendientes = await ObtenerDescendientesIdsAsync(categoriaIdExcluir.Value);
                if (descendientes.Contains(categoriaPadreId))
                    return "No puedes asignar una subcategoría propia como padre.";
            }

            return null;
        }

        private async Task<HashSet<int>> ObtenerDescendientesIdsAsync(int categoriaId)
        {
            var todas = await _context.Categorias.AsNoTracking()
                .Select(c => new { c.CategoriaId, c.CategoriaPadreId })
                .ToListAsync();

            var descendientes = new HashSet<int>();
            var cola = new Queue<int>();
            cola.Enqueue(categoriaId);

            while (cola.Count > 0)
            {
                var actual = cola.Dequeue();
                foreach (var hijo in todas.Where(c => c.CategoriaPadreId == actual))
                {
                    if (descendientes.Add(hijo.CategoriaId))
                        cola.Enqueue(hijo.CategoriaId);
                }
            }

            return descendientes;
        }

        private async Task AsignarRutaAsync(Categoria categoria)
        {
            if (categoria.CategoriaPadreId == null)
            {
                categoria.Ruta = categoria.Slug;
                categoria.Nivel = 1;
                return;
            }

            var padre = await _context.Categorias.AsNoTracking()
                .FirstAsync(c => c.CategoriaId == categoria.CategoriaPadreId);
            categoria.Ruta = $"{padre.Ruta}/{categoria.Slug}";
            categoria.Nivel = padre.Nivel + 1;
        }

        private async Task ActualizarRutasHijasAsync(Categoria padre)
        {
            var hijas = await _context.Categorias
                .Where(c => c.CategoriaPadreId == padre.CategoriaId)
                .ToListAsync();
            foreach (var hija in hijas)
            {
                hija.Ruta = $"{padre.Ruta}/{hija.Slug}";
                hija.Nivel = padre.Nivel + 1;
                await ActualizarRutasHijasAsync(hija);
            }
        }

        private async Task<string> ResolverSlugAsync(
            string? slugPedido, string nombre, int? categoriaPadreId, int? excluirCategoriaId)
        {
            if (string.IsNullOrWhiteSpace(slugPedido))
                return await GenerarSlugUnicoAsync(nombre, categoriaPadreId, excluirCategoriaId);

            var slug = GenerarSlug(slugPedido);
            var ocupado = await _context.Categorias.AnyAsync(c =>
                c.Slug == slug && (excluirCategoriaId == null || c.CategoriaId != excluirCategoriaId));
            if (ocupado)
                throw new InvalidOperationException("Ese slug ya está en uso.");

            return slug;
        }

        private async Task<string> GenerarSlugUnicoAsync(
            string nombre, int? categoriaPadreId, int? excluirCategoriaId = null)
        {
            var baseSlug = GenerarSlug(nombre);

            if (categoriaPadreId.HasValue)
            {
                var padre = await _context.Categorias.AsNoTracking()
                    .FirstOrDefaultAsync(c => c.CategoriaId == categoriaPadreId);
                if (padre != null)
                    baseSlug = $"{padre.Slug}-{baseSlug}";
            }

            var slug = baseSlug;
            var sufijo = 2;
            while (await _context.Categorias.AnyAsync(c =>
                       c.Slug == slug &&
                       (excluirCategoriaId == null || c.CategoriaId != excluirCategoriaId)))
            {
                slug = $"{baseSlug}-{sufijo}";
                sufijo++;
            }

            return slug;
        }

        private static string GenerarSlug(string texto)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var c in texto.Trim().ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(c)) sb.Append(c);
                else if (c == ' ' || c == '-' || c == '_') sb.Append('-');
                else if (c == 'á') sb.Append('a');
                else if (c == 'é') sb.Append('e');
                else if (c == 'í') sb.Append('i');
                else if (c == 'ó') sb.Append('o');
                else if (c == 'ú' || c == 'ü') sb.Append('u');
                else if (c == 'ñ') sb.Append('n');
            }
            return System.Text.RegularExpressions.Regex.Replace(sb.ToString(), "-+", "-").Trim('-');
        }
    }
}
