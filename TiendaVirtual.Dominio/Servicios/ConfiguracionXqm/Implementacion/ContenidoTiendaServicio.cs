using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TiendaVirtual.Dominio.Modelo.ConfiguracionXqm;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.ConfiguracionXqm;

namespace TiendaVirtual.Dominio.Servicios.ConfiguracionXqm.Implementacion
{
    public class ContenidoTiendaServicio : IContenidoTiendaServicio
    {
        private readonly TiendaVirtualDbContext _context;
        private readonly ILogger<ContenidoTiendaServicio> _logger;

        public ContenidoTiendaServicio(TiendaVirtualDbContext context, ILogger<ContenidoTiendaServicio> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<ResultadoOperacion<List<PaginaDto>>> ListarPaginasAsync()
        {
            try
            {
                var items = await _context.Paginas.AsNoTracking()
                    .OrderBy(p => p.OrdenFooter).ThenBy(p => p.Titulo)
                    .ToListAsync();
                return ResultadoOperacion<List<PaginaDto>>.SetExito(items.Select(MapearPagina).ToList());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al listar páginas");
                return ResultadoOperacion<List<PaginaDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<PaginaDto>> GuardarPaginaAsync(int? id, GuardarPaginaDto dto)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(dto.Titulo))
                    return ResultadoOperacion<PaginaDto>.SetError("El título es obligatorio.");

                var estado = dto.Estado == Pagina.EstadoPublicada ? Pagina.EstadoPublicada : Pagina.EstadoBorrador;
                var slug = string.IsNullOrWhiteSpace(dto.Slug) ? Slug(dto.Titulo) : Slug(dto.Slug);
                if (string.IsNullOrWhiteSpace(slug))
                    return ResultadoOperacion<PaginaDto>.SetError("El slug no es válido.");

                var ocupado = await _context.Paginas.AnyAsync(p => p.Slug == slug && p.PaginaId != (id ?? 0));
                if (ocupado)
                    return ResultadoOperacion<PaginaDto>.SetError("Ya existe una página con esa dirección.");

                Pagina pagina;
                if (id is int paginaId)
                {
                    pagina = await _context.Paginas.FirstOrDefaultAsync(p => p.PaginaId == paginaId)
                        ?? throw new InvalidOperationException("no");
                }
                else
                {
                    pagina = new Pagina { FechaCreacion = DateTime.UtcNow };
                    _context.Paginas.Add(pagina);
                }

                pagina.Titulo = dto.Titulo.Trim();
                pagina.Slug = slug;
                pagina.Contenido = LimpiarHtml(dto.Contenido);
                pagina.MetaTitulo = Normalizar(dto.MetaTitulo, 160);
                pagina.MetaDescripcion = Normalizar(dto.MetaDescripcion, 300);
                pagina.MostrarFooter = dto.MostrarFooter;
                pagina.OrdenFooter = dto.OrdenFooter;
                pagina.Estado = estado;
                pagina.FechaActualizacion = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                return ResultadoOperacion<PaginaDto>.SetExito(MapearPagina(pagina));
            }
            catch (InvalidOperationException)
            {
                return ResultadoOperacion<PaginaDto>.SetError("Página no encontrada.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al guardar página");
                return ResultadoOperacion<PaginaDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<bool>> EliminarPaginaAsync(int id)
        {
            try
            {
                var pagina = await _context.Paginas.FirstOrDefaultAsync(p => p.PaginaId == id);
                if (pagina == null) return ResultadoOperacion<bool>.SetError("Página no encontrada.");
                var enMenu = await _context.MenuItems.AnyAsync(m => m.PaginaId == id);
                if (enMenu)
                    return ResultadoOperacion<bool>.SetError("Quita esta página del menú antes de eliminarla.");
                _context.Paginas.Remove(pagina);
                await _context.SaveChangesAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al eliminar página");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<List<PaginaPublicaDto>>> ListarFooterAsync()
        {
            try
            {
                var items = await _context.Paginas.AsNoTracking()
                    .Where(p => p.Estado == Pagina.EstadoPublicada && p.MostrarFooter)
                    .OrderBy(p => p.OrdenFooter).ThenBy(p => p.Titulo)
                    .Select(p => new PaginaPublicaDto
                    {
                        PaginaId = p.PaginaId,
                        Titulo = p.Titulo,
                        Slug = p.Slug,
                        MetaTitulo = p.MetaTitulo,
                        MetaDescripcion = p.MetaDescripcion
                    })
                    .ToListAsync();
                return ResultadoOperacion<List<PaginaPublicaDto>>.SetExito(items);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al listar páginas del pie");
                return ResultadoOperacion<List<PaginaPublicaDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<PaginaPublicaDto>> ObtenerPaginaPublicaAsync(string slug)
        {
            try
            {
                var pagina = await _context.Paginas.AsNoTracking()
                    .FirstOrDefaultAsync(p => p.Slug == slug && p.Estado == Pagina.EstadoPublicada);
                if (pagina == null) return ResultadoOperacion<PaginaPublicaDto>.SetError("Página no encontrada.");
                return ResultadoOperacion<PaginaPublicaDto>.SetExito(new PaginaPublicaDto
                {
                    PaginaId = pagina.PaginaId,
                    Titulo = pagina.Titulo,
                    Slug = pagina.Slug,
                    Contenido = pagina.Contenido,
                    MetaTitulo = pagina.MetaTitulo,
                    MetaDescripcion = pagina.MetaDescripcion
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener página");
                return ResultadoOperacion<PaginaPublicaDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<List<MenuItemDto>>> ListarMenuAsync(bool soloActivos)
        {
            try
            {
                var query = _context.MenuItems.AsNoTracking().Include(m => m.Pagina).AsQueryable();
                if (soloActivos) query = query.Where(m => m.Activo);
                var items = await query.OrderBy(m => m.Orden).ThenBy(m => m.MenuItemId).ToListAsync();
                var slugs = await SlugsCategoriaAsync(items);
                return ResultadoOperacion<List<MenuItemDto>>.SetExito(
                    items.Select(m => MapearMenu(m, slugs)).ToList());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al listar menú");
                return ResultadoOperacion<List<MenuItemDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<MenuItemDto>> GuardarMenuAsync(int? id, GuardarMenuItemDto dto)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(dto.Titulo))
                    return ResultadoOperacion<MenuItemDto>.SetError("El texto del menú es obligatorio.");

                var tipo = dto.TipoDestino?.Trim().ToLowerInvariant();
                if (tipo is not (MenuItem.DestinoCategoria or MenuItem.DestinoPagina or MenuItem.DestinoUrl))
                    return ResultadoOperacion<MenuItemDto>.SetError("El destino debe ser categoría, página o dirección.");

                if (tipo == MenuItem.DestinoCategoria)
                {
                    var existe = dto.CategoriaId is int cid &&
                        await _context.Categorias.AnyAsync(c => c.CategoriaId == cid);
                    if (!existe) return ResultadoOperacion<MenuItemDto>.SetError("Elige una categoría válida.");
                }
                else if (tipo == MenuItem.DestinoPagina)
                {
                    var existe = dto.PaginaId is int pid &&
                        await _context.Paginas.AnyAsync(p => p.PaginaId == pid);
                    if (!existe) return ResultadoOperacion<MenuItemDto>.SetError("Elige una página válida.");
                }
                else if (string.IsNullOrWhiteSpace(dto.Url) || !UrlValida(dto.Url))
                {
                    return ResultadoOperacion<MenuItemDto>.SetError("La dirección debe empezar con / o con http.");
                }

                MenuItem item;
                if (id is int menuId)
                {
                    item = await _context.MenuItems.Include(m => m.Pagina)
                        .FirstOrDefaultAsync(m => m.MenuItemId == menuId)
                        ?? throw new InvalidOperationException("no");
                }
                else
                {
                    item = new MenuItem { FechaCreacion = DateTime.UtcNow };
                    _context.MenuItems.Add(item);
                }

                item.Titulo = dto.Titulo.Trim();
                item.TipoDestino = tipo;
                item.CategoriaId = tipo == MenuItem.DestinoCategoria ? dto.CategoriaId : null;
                item.PaginaId = tipo == MenuItem.DestinoPagina ? dto.PaginaId : null;
                item.Url = tipo == MenuItem.DestinoUrl ? dto.Url!.Trim() : null;
                item.Destacado = dto.Destacado;
                item.AbrirNuevaPestana = dto.AbrirNuevaPestana;
                item.Orden = dto.Orden;
                item.Activo = dto.Activo;
                item.FechaActualizacion = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                if (item.PaginaId is int paginaId)
                    item.Pagina = await _context.Paginas.AsNoTracking().FirstOrDefaultAsync(p => p.PaginaId == paginaId);

                var slugs = await SlugsCategoriaAsync(new[] { item });
                return ResultadoOperacion<MenuItemDto>.SetExito(MapearMenu(item, slugs));
            }
            catch (InvalidOperationException)
            {
                return ResultadoOperacion<MenuItemDto>.SetError("Ítem de menú no encontrado.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al guardar menú");
                return ResultadoOperacion<MenuItemDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<bool>> EliminarMenuAsync(int id)
        {
            try
            {
                var item = await _context.MenuItems.FirstOrDefaultAsync(m => m.MenuItemId == id);
                if (item == null) return ResultadoOperacion<bool>.SetError("Ítem no encontrado.");
                _context.MenuItems.Remove(item);
                await _context.SaveChangesAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al eliminar menú");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<List<PreguntaFrecuenteDto>>> ListarPreguntasAsync(bool soloActivas)
        {
            try
            {
                var query = _context.PreguntasFrecuentes.AsNoTracking().AsQueryable();
                if (soloActivas) query = query.Where(p => p.Activo);
                var items = await query.OrderBy(p => p.Orden).ThenBy(p => p.PreguntaFrecuenteId).ToListAsync();
                return ResultadoOperacion<List<PreguntaFrecuenteDto>>.SetExito(items.Select(MapearPregunta).ToList());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al listar preguntas");
                return ResultadoOperacion<List<PreguntaFrecuenteDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<PreguntaFrecuenteDto>> GuardarPreguntaAsync(int? id, GuardarPreguntaFrecuenteDto dto)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(dto.Pregunta) || string.IsNullOrWhiteSpace(dto.Respuesta))
                    return ResultadoOperacion<PreguntaFrecuenteDto>.SetError("La pregunta y la respuesta son obligatorias.");

                PreguntaFrecuente item;
                if (id is int preguntaId)
                {
                    item = await _context.PreguntasFrecuentes.FirstOrDefaultAsync(p => p.PreguntaFrecuenteId == preguntaId)
                        ?? throw new InvalidOperationException("no");
                }
                else
                {
                    item = new PreguntaFrecuente { FechaCreacion = DateTime.UtcNow };
                    _context.PreguntasFrecuentes.Add(item);
                }

                item.Categoria = Normalizar(dto.Categoria, 100);
                item.Pregunta = dto.Pregunta.Trim();
                item.Respuesta = dto.Respuesta.Trim();
                item.Orden = dto.Orden;
                item.Activo = dto.Activo;
                item.FechaActualizacion = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                return ResultadoOperacion<PreguntaFrecuenteDto>.SetExito(MapearPregunta(item));
            }
            catch (InvalidOperationException)
            {
                return ResultadoOperacion<PreguntaFrecuenteDto>.SetError("Pregunta no encontrada.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al guardar pregunta");
                return ResultadoOperacion<PreguntaFrecuenteDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<bool>> EliminarPreguntaAsync(int id)
        {
            try
            {
                var item = await _context.PreguntasFrecuentes.FirstOrDefaultAsync(p => p.PreguntaFrecuenteId == id);
                if (item == null) return ResultadoOperacion<bool>.SetError("Pregunta no encontrada.");
                _context.PreguntasFrecuentes.Remove(item);
                await _context.SaveChangesAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al eliminar pregunta");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        private async Task<Dictionary<int, string>> SlugsCategoriaAsync(IEnumerable<MenuItem> items)
        {
            var ids = items.Where(m => m.CategoriaId is int).Select(m => m.CategoriaId!.Value).Distinct().ToList();
            if (ids.Count == 0) return new Dictionary<int, string>();
            return await _context.Categorias.AsNoTracking()
                .Where(c => ids.Contains(c.CategoriaId))
                .ToDictionaryAsync(c => c.CategoriaId, c => c.Slug);
        }

        private static PaginaDto MapearPagina(Pagina p) => new()
        {
            PaginaId = p.PaginaId,
            Titulo = p.Titulo,
            Slug = p.Slug,
            Contenido = p.Contenido,
            MetaTitulo = p.MetaTitulo,
            MetaDescripcion = p.MetaDescripcion,
            MostrarFooter = p.MostrarFooter,
            OrdenFooter = p.OrdenFooter,
            Estado = p.Estado
        };

        private static MenuItemDto MapearMenu(MenuItem m, IReadOnlyDictionary<int, string> slugs) => new()
        {
            MenuItemId = m.MenuItemId,
            Titulo = m.Titulo,
            TipoDestino = m.TipoDestino,
            CategoriaId = m.CategoriaId,
            PaginaId = m.PaginaId,
            Url = m.Url,
            Href = ResolverHref(m, slugs),
            Destacado = m.Destacado,
            AbrirNuevaPestana = m.AbrirNuevaPestana,
            Orden = m.Orden,
            Activo = m.Activo
        };

        private static string ResolverHref(MenuItem m, IReadOnlyDictionary<int, string> slugs)
        {
            if (m.TipoDestino == MenuItem.DestinoCategoria && m.CategoriaId is int id && slugs.TryGetValue(id, out var slug))
                return $"/catalogo/categoria/{slug}";
            if (m.TipoDestino == MenuItem.DestinoPagina && m.Pagina != null)
                return RutaPagina(m.Pagina.Slug);
            return string.IsNullOrWhiteSpace(m.Url) ? "/" : m.Url.Trim();
        }

        public static string RutaPagina(string slug) => slug switch
        {
            "terminos-y-condiciones" => "/terminos-y-condiciones",
            "politicas-de-envio" => "/politicas-de-envio",
            "politica-de-privacidad" => "/politica-de-privacidad",
            "preguntas-frecuentes" => "/preguntas-frecuentes",
            _ => $"/p/{slug}"
        };

        private static PreguntaFrecuenteDto MapearPregunta(PreguntaFrecuente p) => new()
        {
            PreguntaFrecuenteId = p.PreguntaFrecuenteId,
            Categoria = p.Categoria,
            Pregunta = p.Pregunta,
            Respuesta = p.Respuesta,
            Orden = p.Orden,
            Activo = p.Activo
        };

        private static string? LimpiarHtml(string? html)
        {
            if (string.IsNullOrWhiteSpace(html)) return null;
            var limpio = Regex.Replace(html, @"</?(script|style|iframe|object|embed|form|input|button|textarea|select|svg|math|template)\b[^>]*>", "", RegexOptions.IgnoreCase);
            limpio = Regex.Replace(limpio, @"\s(on\w+|style)\s*=\s*(""[^""]*""|'[^']*'|[^\s>]+)", "", RegexOptions.IgnoreCase);
            limpio = Regex.Replace(limpio, @"javascript\s*:", "", RegexOptions.IgnoreCase);
            return string.IsNullOrWhiteSpace(limpio) ? null : limpio.Trim();
        }

        private static string? Normalizar(string? valor, int max)
        {
            if (string.IsNullOrWhiteSpace(valor)) return null;
            var limpio = valor.Trim();
            return limpio.Length <= max ? limpio : limpio[..max];
        }

        private static bool UrlValida(string url)
        {
            var valor = url.Trim();
            return valor.StartsWith('/') || valor.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || valor.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        }

        private static string Slug(string texto)
        {
            var normalizado = texto.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (var c in normalizado)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                if (char.IsLetterOrDigit(c)) sb.Append(c);
                else if (c is ' ' or '-' or '_') sb.Append('-');
            }
            return Regex.Replace(sb.ToString(), "-+", "-").Trim('-');
        }
    }
}
