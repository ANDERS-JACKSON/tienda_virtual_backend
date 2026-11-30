using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;
using TiendaVirtual.Dominio.Modelo.CatalogoXqm;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.CatalogoXqm;

namespace TiendaVirtual.Dominio.Servicios.CatalogoXqm.Implementacion
{
    public class AtributoServicio : IAtributoServicio
    {
        private static readonly HashSet<string> SlugsReservados = new(StringComparer.OrdinalIgnoreCase)
        {
            "q", "marca", "precio", "orden", "pagina", "por_pagina", "oferta",
            "novedades", "categoria", "tipo", "vendedor", "coleccion", "busqueda"
        };

        private static readonly HashSet<string> TiposValidos = new(StringComparer.OrdinalIgnoreCase)
        {
            Atributo.TipoTexto, Atributo.TipoColor, Atributo.TipoNumero
        };

        private static readonly HashSet<string> NivelesValidos = new(StringComparer.OrdinalIgnoreCase)
        {
            Atributo.NivelVariante, Atributo.NivelProducto
        };

        private readonly TiendaVirtualDbContext _context;
        private readonly ILogger<AtributoServicio> _logger;

        public AtributoServicio(TiendaVirtualDbContext context, ILogger<AtributoServicio> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<ResultadoOperacion<List<AtributoDto>>> ListarPublicosAsync()
        {
            try
            {
                var items = await ConsultaBase()
                    .Where(a => a.Activo)
                    .OrderBy(a => a.Orden).ThenBy(a => a.Nombre)
                    .ToListAsync();
                return ResultadoOperacion<List<AtributoDto>>.SetExito(
                    items.Select(a => Mapear(a, soloValoresActivos: true)).ToList());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error listando atributos públicos.");
                return ResultadoOperacion<List<AtributoDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<List<AtributoDto>>> ListarParaCategoriaAsync(int categoriaId)
        {
            try
            {
                var categoria = await _context.Categorias.AsNoTracking()
                    .FirstOrDefaultAsync(c => c.CategoriaId == categoriaId);
                if (categoria == null)
                    return ResultadoOperacion<List<AtributoDto>>.SetError("Categoría no encontrada.");

                var ids = await ObtenerCategoriaConAncestrosAsync(categoriaId);
                var atributoIds = await _context.CategoriaAtributos.AsNoTracking()
                    .Where(ca => ids.Contains(ca.CategoriaId))
                    .Select(ca => ca.AtributoId)
                    .Distinct()
                    .ToListAsync();

                var items = await ConsultaBase()
                    .Where(a => a.Activo && atributoIds.Contains(a.AtributoId))
                    .OrderBy(a => a.Orden).ThenBy(a => a.Nombre)
                    .ToListAsync();

                return ResultadoOperacion<List<AtributoDto>>.SetExito(
                    items.Select(a => Mapear(a, soloValoresActivos: true)).ToList());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error listando atributos de la categoría {Id}.", categoriaId);
                return ResultadoOperacion<List<AtributoDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<List<AtributoDto>>> ListarAdminAsync()
        {
            try
            {
                var items = await ConsultaBase()
                    .OrderBy(a => a.Orden).ThenBy(a => a.Nombre)
                    .ToListAsync();
                var usos = await ObtenerUsosAtributoAsync(items.Select(a => a.AtributoId).ToList());
                return ResultadoOperacion<List<AtributoDto>>.SetExito(
                    items.Select(a => Mapear(a, soloValoresActivos: false, usos.Contains(a.AtributoId))).ToList());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error listando atributos de admin.");
                return ResultadoOperacion<List<AtributoDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<AtributoDto>> ObtenerAdminAsync(int id)
        {
            try
            {
                var atributo = await ConsultaBase().FirstOrDefaultAsync(a => a.AtributoId == id);
                if (atributo == null)
                    return ResultadoOperacion<AtributoDto>.SetError("Atributo no encontrado.");
                var enUso = await AtributoEnUsoAsync(id);
                return ResultadoOperacion<AtributoDto>.SetExito(Mapear(atributo, soloValoresActivos: false, enUso));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo el atributo {Id}.", id);
                return ResultadoOperacion<AtributoDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<AtributoDto>> GuardarAsync(GuardarAtributoDto dto, int? id)
        {
            try
            {
                if (dto == null || string.IsNullOrWhiteSpace(dto.Nombre))
                    return ResultadoOperacion<AtributoDto>.SetError("El nombre es obligatorio.");

                var tipo = (dto.Tipo ?? Atributo.TipoTexto).Trim().ToLowerInvariant();
                var nivel = (dto.Nivel ?? Atributo.NivelVariante).Trim().ToLowerInvariant();
                if (!TiposValidos.Contains(tipo))
                    return ResultadoOperacion<AtributoDto>.SetError("Tipo inválido. Use texto, color o numero.");
                if (!NivelesValidos.Contains(nivel))
                    return ResultadoOperacion<AtributoDto>.SetError("Nivel inválido. Use variante o producto.");

                var slug = SlugDe(string.IsNullOrWhiteSpace(dto.Slug) ? dto.Nombre : dto.Slug);
                if (string.IsNullOrWhiteSpace(slug))
                    return ResultadoOperacion<AtributoDto>.SetError("El slug no es válido.");
                if (SlugsReservados.Contains(slug))
                    return ResultadoOperacion<AtributoDto>.SetError("Ese slug está reservado para el catálogo.");

                Atributo atributo;
                if (id == null)
                {
                    if (await _context.Atributos.AnyAsync(a => a.Slug == slug))
                        return ResultadoOperacion<AtributoDto>.SetError("Ese slug ya está en uso.");
                    atributo = new Atributo();
                    _context.Atributos.Add(atributo);
                }
                else
                {
                    var existente = await _context.Atributos
                        .Include(a => a.Valores)
                        .FirstOrDefaultAsync(a => a.AtributoId == id);
                    if (existente == null)
                        return ResultadoOperacion<AtributoDto>.SetError("Atributo no encontrado.");
                    atributo = existente;
                    if (await _context.Atributos.AnyAsync(a => a.Slug == slug && a.AtributoId != atributo.AtributoId))
                        return ResultadoOperacion<AtributoDto>.SetError("Ese slug ya está en uso.");

                    var enUso = await AtributoEnUsoAsync(atributo.AtributoId);
                    if (enUso)
                    {
                        tipo = atributo.Tipo;
                        nivel = atributo.Nivel;
                    }
                }

                atributo.Nombre = dto.Nombre.Trim();
                atributo.Slug = slug;
                atributo.Tipo = tipo;
                atributo.Nivel = nivel;
                atributo.Orden = dto.Orden;
                atributo.UsarEnFiltro = dto.UsarEnFiltro;
                atributo.Activo = dto.Activo;
                await _context.SaveChangesAsync();

                var errorValores = await ReemplazarValoresAsync(atributo, dto.Valores ?? new(), tipo);
                if (errorValores != null)
                    return ResultadoOperacion<AtributoDto>.SetError(errorValores);

                var recargado = await ConsultaBase().FirstAsync(a => a.AtributoId == atributo.AtributoId);
                var usos = await AtributoEnUsoAsync(atributo.AtributoId);
                return ResultadoOperacion<AtributoDto>.SetExito(Mapear(recargado, soloValoresActivos: false, usos));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error guardando atributo.");
                return ResultadoOperacion<AtributoDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<bool>> EliminarAsync(int id)
        {
            try
            {
                var atributo = await _context.Atributos.FirstOrDefaultAsync(a => a.AtributoId == id);
                if (atributo == null)
                    return ResultadoOperacion<bool>.SetError("Atributo no encontrado.");

                if (await AtributoEnUsoAsync(id))
                {
                    atributo.Activo = false;
                    await _context.SaveChangesAsync();
                    return ResultadoOperacion<bool>.SetError(
                        "El atributo está en uso. Se desactivó para que no aparezca en filtros.");
                }

                _context.Atributos.Remove(atributo);
                await _context.SaveChangesAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando atributo {Id}.", id);
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        private IQueryable<Atributo> ConsultaBase() =>
            _context.Atributos.AsNoTracking()
                .Include(a => a.Valores);

        private async Task<string?> ReemplazarValoresAsync(
            Atributo atributo, List<GuardarAtributoValorDto> incoming, string tipo)
        {
            var existentes = await _context.AtributosValor
                .Where(v => v.AtributoId == atributo.AtributoId)
                .ToListAsync();

            var idsUsados = await _context.ProductoAtributosValor.AsNoTracking()
                .Where(p => existentes.Select(v => v.AtributoValorId).Contains(p.AtributoValorId))
                .Select(p => p.AtributoValorId)
                .ToListAsync();
            idsUsados.AddRange(await _context.VarianteAtributosValor.AsNoTracking()
                .Where(v => existentes.Select(x => x.AtributoValorId).Contains(v.AtributoValorId))
                .Select(v => v.AtributoValorId)
                .ToListAsync());
            var enUso = idsUsados.ToHashSet();

            var slugsVistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var idsConservados = new HashSet<int>();
            var orden = 0;

            foreach (var item in incoming)
            {
                if (string.IsNullOrWhiteSpace(item.Valor))
                    return "Cada valor debe tener un nombre.";

                var valorSlug = SlugDe(string.IsNullOrWhiteSpace(item.Slug) ? item.Valor : item.Slug);
                if (string.IsNullOrWhiteSpace(valorSlug))
                    return "Hay un valor con slug vacío.";
                if (!slugsVistos.Add(valorSlug))
                    return $"El slug '{valorSlug}' está repetido.";

                string? hex = null;
                if (tipo == Atributo.TipoColor && !string.IsNullOrWhiteSpace(item.CodigoHex))
                {
                    hex = item.CodigoHex.Trim().ToUpperInvariant();
                    if (!Regex.IsMatch(hex, "^#[0-9A-F]{6}$"))
                        return "El color debe tener el formato #RRGGBB.";
                }

                var entidad = item.AtributoValorId is > 0
                    ? existentes.FirstOrDefault(v => v.AtributoValorId == item.AtributoValorId)
                    : existentes.FirstOrDefault(v => v.Slug == valorSlug);

                if (entidad == null)
                {
                    entidad = new AtributoValor { AtributoId = atributo.AtributoId };
                    _context.AtributosValor.Add(entidad);
                }

                entidad.Valor = item.Valor.Trim();
                entidad.Slug = valorSlug;
                entidad.CodigoHex = hex;
                entidad.Activo = item.Activo;
                entidad.Orden = item.Orden != 0 ? item.Orden : orden;
                orden++;
                if (entidad.AtributoValorId > 0)
                    idsConservados.Add(entidad.AtributoValorId);
            }

            foreach (var viejo in existentes.Where(v => !idsConservados.Contains(v.AtributoValorId)))
            {
                var sigueEnIncoming = incoming.Any(i =>
                    string.Equals(SlugDe(string.IsNullOrWhiteSpace(i.Slug) ? i.Valor : i.Slug), viejo.Slug, StringComparison.OrdinalIgnoreCase));
                if (sigueEnIncoming) continue;

                if (enUso.Contains(viejo.AtributoValorId))
                {
                    viejo.Activo = false;
                }
                else
                {
                    _context.AtributosValor.Remove(viejo);
                }
            }

            await _context.SaveChangesAsync();
            return null;
        }

        private async Task<bool> AtributoEnUsoAsync(int atributoId)
        {
            var valorIds = _context.AtributosValor.Where(v => v.AtributoId == atributoId).Select(v => v.AtributoValorId);
            return await _context.ProductoAtributosValor.AnyAsync(p => valorIds.Contains(p.AtributoValorId))
                || await _context.VarianteAtributosValor.AnyAsync(v => valorIds.Contains(v.AtributoValorId));
        }

        private async Task<HashSet<int>> ObtenerUsosAtributoAsync(List<int> atributoIds)
        {
            if (atributoIds.Count == 0) return new HashSet<int>();
            var deProducto = await _context.ProductoAtributosValor.AsNoTracking()
                .Where(p => atributoIds.Contains(p.AtributoValor.AtributoId))
                .Select(p => p.AtributoValor.AtributoId)
                .Distinct()
                .ToListAsync();
            var deVariante = await _context.VarianteAtributosValor.AsNoTracking()
                .Where(v => atributoIds.Contains(v.AtributoValor.AtributoId))
                .Select(v => v.AtributoValor.AtributoId)
                .Distinct()
                .ToListAsync();
            return deProducto.Concat(deVariante).ToHashSet();
        }

        private async Task<HashSet<int>> ObtenerCategoriaConAncestrosAsync(int categoriaId)
        {
            var jerarquia = await _context.Categorias.AsNoTracking()
                .Select(c => new { c.CategoriaId, c.CategoriaPadreId })
                .ToListAsync();
            var porId = jerarquia.ToDictionary(c => c.CategoriaId);
            var resultado = new HashSet<int> { categoriaId };
            var actual = categoriaId;
            while (porId.TryGetValue(actual, out var nodo) && nodo.CategoriaPadreId is int padre)
            {
                if (!resultado.Add(padre)) break;
                actual = padre;
            }
            return resultado;
        }

        private static AtributoDto Mapear(Atributo a, bool soloValoresActivos, bool enUso = false) => new()
        {
            AtributoId = a.AtributoId,
            Nombre = a.Nombre,
            Slug = a.Slug,
            Tipo = a.Tipo,
            Nivel = a.Nivel,
            Orden = a.Orden,
            UsarEnFiltro = a.UsarEnFiltro,
            Activo = a.Activo,
            EnUso = enUso,
            Valores = a.Valores
                .Where(v => !soloValoresActivos || v.Activo)
                .OrderBy(v => v.Orden).ThenBy(v => v.Valor)
                .Select(v => new AtributoValorDto
                {
                    AtributoValorId = v.AtributoValorId,
                    Valor = v.Valor,
                    Slug = v.Slug,
                    CodigoHex = v.CodigoHex,
                    Activo = v.Activo,
                    Orden = v.Orden
                })
                .ToList()
        };

        private static string SlugDe(string texto)
        {
            var normalizado = texto.Trim().ToLowerInvariant()
                .Replace('á', 'a').Replace('é', 'e').Replace('í', 'i').Replace('ó', 'o')
                .Replace('ú', 'u').Replace('ü', 'u').Replace('ñ', 'n');
            return Regex.Replace(normalizado, "[^a-z0-9]+", "-").Trim('-');
        }
    }
}
