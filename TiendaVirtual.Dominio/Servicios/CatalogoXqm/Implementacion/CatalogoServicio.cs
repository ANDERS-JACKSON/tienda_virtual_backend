using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Text;
using System.Threading.Tasks;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Extensiones.CatalogoXqm;
using TiendaVirtual.Dominio.Extensiones.VendedorXqm;
using TiendaVirtual.Dominio.Servicios.SuscripcionXqm.Implementacion;
using TiendaVirtual.Dominio.Modelo.CatalogoXqm;
using TiendaVirtual.Dominio.Utilidad;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.CatalogoXqm;
using TiendaVirtual.Intercambio.Dto.Sistema;

namespace TiendaVirtual.Dominio.Servicios.CatalogoXqm.Implementacion
{
    public class CatalogoServicio : ICatalogoServicio
    {
        protected readonly TiendaVirtualDbContext _context;
        private readonly ILogger<CatalogoServicio> _logger;
        private readonly IMemoryCache _cache;

        public CatalogoServicio(
            TiendaVirtualDbContext context,
            ILogger<CatalogoServicio> logger,
            IMemoryCache cache)
        {
            _context = context;
            _logger = logger;
            _cache = cache;
        }

        // ─────────────────────────────────────────────────────
        // Listado público con filtros y paginación "cargar más"
        // ─────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<PaginacionRespuestaDto<ProductoListadoDto>>> ListarAsync(
            FiltrosCatalogoDto filtros)
        {
            try
            {
                filtros.Pagina = Math.Max(1, filtros.Pagina);
                filtros.TamanioPagina = Math.Clamp(filtros.TamanioPagina, 1, 48);
                var now = DateTime.UtcNow;

                var query = _context.Productos
                    .AsSplitQuery()
                    .AsNoTracking()
                    .Include(p => p.Vendedor)
                    .Include(p => p.Categoria)
                    .Include(p => p.Imagenes)
                    .Include(p => p.Variantes).ThenInclude(v => v.Stock)
                    .Where(p => p.Estado == TipoEstadoProducto.Activo &&
                                (p.MotivoPausaAdmin == null || p.MotivoPausaAdmin == "") &&
                                p.Vendedor.Estado == TipoEstadoVendedor.Activo)
                    .DondeVendedorTienePlanActivo(_context, now);

                query = await AplicarFiltrosPublicosAsync(query, filtros, now, filtrarPorTienda: true);

                // Precio efectivo = el que muestra la tarjeta (variante más barata con la oferta vigente)
                query = filtros.OrdenarPor switch
                {
                    "precio_asc" => query.OrderBy(PrecioEfectivo(now)).ThenBy(p => p.ProductoId),
                    "precio_desc" => query.OrderByDescending(PrecioEfectivo(now)).ThenBy(p => p.ProductoId),
                    "mas_vendidos" => query.OrderByDescending(p => p.Ventas),
                    "mejor_calificados" => query.OrderByDescending(p => p.CalificacionPromedio)
                                                .ThenByDescending(p => p.TotalResenas),
                    "relevancia" => query.OrderByDescending(p => p.Ventas)
                                         .ThenByDescending(p => p.CalificacionPromedio)
                                         .ThenByDescending(p => p.ProductoId),
                    "novedades" => query.OrderByDescending(p => p.FechaPublicacion)
                                        .ThenByDescending(p => p.ProductoId),
                    _ => query.OrderByDescending(p => p.ProductoId)
                };

                var total = await query.CountAsync();
                var productos = await query
                    .Skip((filtros.Pagina - 1) * filtros.TamanioPagina)
                    .Take(filtros.TamanioPagina)
                    .ToListAsync();

                // Cargar ofertas vigentes en una sola query (para evitar N+1)
                var productosIds = productos.Select(p => p.ProductoId).ToList();
                var ofertasVigentes = await ObtenerOfertasVigentesAsync(productosIds);

                var items = productos.Select(p => MapearAListadoDto(p, ofertasVigentes)).ToList();

                var respuesta = new PaginacionRespuestaDto<ProductoListadoDto>
                {
                    Items = items,
                    Pagina = filtros.Pagina,
                    TamanioPagina = filtros.TamanioPagina,
                    TotalRegistros = total,
                    HayMas = filtros.Pagina * filtros.TamanioPagina < total
                };

                return ResultadoOperacion<PaginacionRespuestaDto<ProductoListadoDto>>.SetExito(respuesta);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en CatalogoServicio.ListarAsync");
                return ResultadoOperacion<PaginacionRespuestaDto<ProductoListadoDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────
        // Detalle del producto (incrementa contador de vistas)
        // ─────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<ProductoDetalleDto>> ObtenerPorSlugAsync(string slug)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(slug))
                    return ResultadoOperacion<ProductoDetalleDto>.SetError("Slug requerido.");

                var producto = await _context.Productos
                    .AsSplitQuery()
                    .Include(p => p.Vendedor)
                    .Include(p => p.Categoria)
                    .Include(p => p.Variantes).ThenInclude(v => v.Stock)
                    .Include(p => p.Imagenes)
                    .Include(p => p.Ofertas).ThenInclude(o => o.VariantesEnlazadas)
                    .FirstOrDefaultAsync(p => p.Slug == slug && p.Estado == TipoEstadoProducto.Activo &&
                        (p.MotivoPausaAdmin == null || p.MotivoPausaAdmin == ""));

                if (producto == null)
                    return ResultadoOperacion<ProductoDetalleDto>.SetError("Producto no encontrado.");

                if (producto.Vendedor.Estado != TipoEstadoVendedor.Activo)
                    return ResultadoOperacion<ProductoDetalleDto>.SetError("Esta tienda no está disponible.");

                var nowDetalle = DateTime.UtcNow;
                var tiendaActiva = await _context.Suscripciones.AnyAsync(s =>
                    s.VendedorId == producto.VendedorId &&
                    ((s.Estado == TipoEstadoSuscripcion.EnPrueba &&
                      s.PruebaTerminaEn.HasValue &&
                      s.PruebaTerminaEn > nowDetalle) ||
                     (s.Estado == TipoEstadoSuscripcion.Activa &&
                      (!s.PeriodoFin.HasValue || s.PeriodoFin > nowDetalle))));
                if (!tiendaActiva)
                    return ResultadoOperacion<ProductoDetalleDto>.SetError("Esta tienda no está disponible.");

                await _context.Productos
                    .Where(p => p.ProductoId == producto.ProductoId)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.Vistas, p => p.Vistas + 1));

                var now = DateTime.UtcNow;

                var tieneStock = producto.Tipo == TipoProducto.Patron ||
                                 producto.Variantes.Any(v => v.Stock != null && v.Stock.CantidadDisponible > 0);

                // Detalle: usa la variante por defecto (primera creada) para el precio mostrado
                // al cargar. El frontend recalcula al cambiar de variante.
                var variantePorDefecto = producto.ObtenerVariantePorDefecto();
                var ofertaVigente = PrecioOfertaUtil.Elegir(producto.Ofertas, variantePorDefecto?.VarianteId, now);
                var precioVariantePorDefecto = variantePorDefecto?.Precio ?? producto.PrecioBase ?? 0;
                var esProductoSinVariantesReales = !producto.Variantes.Any(v => v.Activa)
                    || producto.Variantes.Count(v => v.Activa) == 1;
                var precioCalc = PrecioOfertaUtil.Calcular(
                    precioVariantePorDefecto, ofertaVigente, esProductoSinVariantesReales);
                var precioActual = precioCalc.PrecioActual;
                decimal? precioAnterior = precioCalc.TieneDescuento ? precioCalc.PrecioOriginal : null;

                var totalProductosVendedor = await _context.Productos.CountAsync(p =>
                    p.VendedorId == producto.VendedorId && p.Estado == TipoEstadoProducto.Activo);

                var detalle = new ProductoDetalleDto
                {
                    ProductoId = producto.ProductoId,
                    Nombre = producto.Nombre,
                    Slug = producto.Slug,
                    Descripcion = producto.Descripcion,
                    DescripcionCorta = producto.DescripcionCorta,
                    MetaTitulo = producto.MetaTitulo,
                    MetaDescripcion = producto.MetaDescripcion,
                    Material = producto.Material,
                    Dimensiones = producto.Dimensiones,
                    TieneVariantes = producto.TieneVariantesComprables(),
                    PrecioBase = producto.PrecioBase,
                    DiasElaboracion = producto.DiasElaboracion,
                    Tipo = new EnumeracionDto { Id = (int)producto.Tipo, Nombre = producto.Tipo.ToString() },
                    Vistas = producto.Vistas,
                    CalificacionPromedio = producto.CalificacionPromedio,
                    TotalResenas = producto.TotalResenas,

                    Categoria = producto.Categoria.ToDto(),
                    Vendedor = producto.Vendedor.ToTiendaPublicaDto(totalProductosVendedor),
                    OfertasVigentes = producto.Ofertas
                        .Where(o => o.Activa && o.FechaInicio <= now && o.FechaFin >= now)
                        .OrderByDescending(o => o.OfertaId)
                        .Select(o => o.ToDto())
                        .ToList(),
                    Variantes = producto.Variantes.Where(v => v.Activa)
                        .Select(v => v.ToPublicDto(producto.Tipo))
                        .ToList(),
                    Imagenes = producto.Imagenes.OrderBy(i => i.Orden).Select(i => i.ToDto()).ToList(),
                    OfertaVigente = ofertaVigente?.ToDto(),

                    PrecioActual = precioActual,
                    PrecioAnterior = precioAnterior,
                    VarianteIdDefecto = variantePorDefecto?.VarianteId,
                    TieneStock = tieneStock
                };

                return ResultadoOperacion<ProductoDetalleDto>.SetExito(detalle);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en CatalogoServicio.ObtenerPorSlugAsync");
                return ResultadoOperacion<ProductoDetalleDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────
        // Productos relacionados (misma categoría y mismo tipo)
        // ─────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<List<ProductoListadoDto>>> ObtenerRelacionadosAsync(
            string slug, int cantidad = 10)
        {
            try
            {
                cantidad = Math.Clamp(cantidad, 1, 10);

                var producto = await _context.Productos.AsNoTracking()
                    .FirstOrDefaultAsync(p => p.Slug == slug);
                if (producto == null)
                    return ResultadoOperacion<List<ProductoListadoDto>>.SetExito(new List<ProductoListadoDto>());

                var tipoProducto = producto.Tipo;
                var nowRelacionados = DateTime.UtcNow;
                var productos = await _context.Productos
                    .AsSplitQuery()
                    .AsNoTracking()
                    .Include(p => p.Vendedor)
                    .Include(p => p.Categoria)
                    .Include(p => p.Imagenes)
                    .Include(p => p.Variantes).ThenInclude(v => v.Stock)
                    .Where(p => p.CategoriaId == producto.CategoriaId &&
                                p.Tipo == tipoProducto &&
                                p.ProductoId != producto.ProductoId &&
                                p.Estado == TipoEstadoProducto.Activo &&
                                (p.MotivoPausaAdmin == null || p.MotivoPausaAdmin == "") &&
                                p.Vendedor.Estado == TipoEstadoVendedor.Activo)
                    .DondeVendedorTienePlanActivo(_context, nowRelacionados)
                    .OrderByDescending(p => p.Ventas)
                    .Take(cantidad)
                    .ToListAsync();

                var ofertasVigentes = await ObtenerOfertasVigentesAsync(
                    productos.Select(p => p.ProductoId).ToList());

                var items = productos.Select(p => MapearAListadoDto(p, ofertasVigentes)).ToList();
                return ResultadoOperacion<List<ProductoListadoDto>>.SetExito(items);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en CatalogoServicio.ObtenerRelacionadosAsync");
                return ResultadoOperacion<List<ProductoListadoDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────
        // Productos públicos de un vendedor específico
        // ─────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<PaginacionRespuestaDto<ProductoListadoDto>>> ListarPorVendedorAsync(
            int vendedorId, int pagina, int tamanioPagina)
        {
            return await ListarAsync(new FiltrosCatalogoDto
            {
                VendedorId = vendedorId,
                Pagina = pagina,
                TamanioPagina = tamanioPagina,
                OrdenarPor = "mas_vendidos"
            });
        }

        // ─────────────────────────────────────────────────────
        // HELPERS PRIVADOS
        // ─────────────────────────────────────────────────────
        /// <summary>
        /// Filtros del listado público. Las facetas de tienda usan el mismo criterio
        /// sin recortar por vendedor, para que el número de cada tienda sea el de esa página.
        /// </summary>
        private async Task<IQueryable<Producto>> AplicarFiltrosPublicosAsync(
            IQueryable<Producto> query,
            FiltrosCatalogoDto filtros,
            DateTime now,
            bool filtrarPorTienda)
        {
            // Endpoint público: listas y texto con tope para que una URL manipulada
            // no genere consultas enormes (cientos de ids o búsquedas kilométricas).
            const int maxIds = 30;
            filtros.CategoriaIds = filtros.CategoriaIds?.Distinct().Take(maxIds).ToList();
            filtros.VendedorIds = filtros.VendedorIds?.Distinct().Take(maxIds).ToList();
            filtros.AtributoFiltros = filtros.AtributoFiltros?.Take(maxIds).ToList();
            if (filtros.Busqueda?.Length > 100) filtros.Busqueda = filtros.Busqueda[..100];
            if (filtros.PrecioMin < 0) filtros.PrecioMin = null;
            if (filtros.PrecioMax < 0) filtros.PrecioMax = null;

            var idsCategoriaSolicitados = new List<int>();
            if (filtros.CategoriaIds is { Count: > 0 })
                idsCategoriaSolicitados.AddRange(filtros.CategoriaIds);
            else if (filtros.CategoriaId.HasValue)
                idsCategoriaSolicitados.Add(filtros.CategoriaId.Value);

            if (idsCategoriaSolicitados.Count > 0)
            {
                var ids = await ObtenerCategoriasConDescendientesAsync(idsCategoriaSolicitados);
                query = query.Where(p => ids.Contains(p.CategoriaId));
            }

            if (filtrarPorTienda)
            {
                if (filtros.VendedorIds is { Count: > 0 })
                    query = query.Where(p => filtros.VendedorIds.Contains(p.VendedorId));
                else if (filtros.VendedorId.HasValue)
                    query = query.Where(p => p.VendedorId == filtros.VendedorId);
            }

            if (filtros.ColeccionId.HasValue)
            {
                var coleccionId = filtros.ColeccionId.Value;
                query = query.Where(p => _context.ColeccionProductos.Any(cp =>
                    cp.ColeccionId == coleccionId && cp.ProductoId == p.ProductoId));
            }
            else if (filtros.EnCualquierColeccion == true)
            {
                query = query.Where(p => _context.ColeccionProductos.Any(cp =>
                    cp.ProductoId == p.ProductoId && cp.Coleccion.Activa));
            }

            if (!string.IsNullOrWhiteSpace(filtros.Busqueda))
            {
                var b = filtros.Busqueda.Trim().ToLower();
                query = query.Where(p =>
                    p.Nombre.ToLower().Contains(b) ||
                    (p.DescripcionCorta != null && p.DescripcionCorta.ToLower().Contains(b)) ||
                    p.Vendedor.NombreTienda.ToLower().Contains(b));
            }

            if (filtros.PrecioMin.HasValue)
            {
                var min = filtros.PrecioMin.Value;
                query = query.Where(CompararPrecio(now, min, mayorIgual: true));
            }

            if (filtros.PrecioMax.HasValue)
            {
                var max = filtros.PrecioMax.Value;
                query = query.Where(CompararPrecio(now, max, mayorIgual: false));
            }

            if (filtros.TipoProducto.HasValue)
                query = query.Where(p => (int)p.Tipo == filtros.TipoProducto);

            if (filtros.SoloConOferta == true)
            {
                query = query.Where(p => p.Ofertas.Any(o =>
                    o.Activa && o.FechaInicio <= now && o.FechaFin >= now));
            }

            if (filtros.DescuentoMinimoPorcentaje is > 0 and <= 99)
            {
                var minimo = filtros.DescuentoMinimoPorcentaje.Value;
                query = query.Where(p => p.Ofertas.Any(o =>
                    o.Activa && o.FechaInicio <= now && o.FechaFin >= now
                    && o.PorcentajeDescuento != null && o.PorcentajeDescuento >= minimo));
            }

            if (filtros.SoloNovedades == true)
            {
                var dias = filtros.DiasNovedad is > 0 and <= 90 ? filtros.DiasNovedad.Value : 30;
                var desde = now.AddDays(-dias);
                query = query.Where(p =>
                    p.FechaPublicacion != null && p.FechaPublicacion >= desde);
            }

            query = AplicarFiltrosAtributo(query, ParseAtributoFiltros(filtros.AtributoFiltros));

            return query;
        }

        /// <summary>
        /// Precio que muestra la tarjeta del catálogo, traducible a SQL: variante activa más
        /// barata (o precio base) con la oferta vigente a nivel producto más reciente
        /// (porcentaje, o precio fijo si hay una sola variante). Antes ordenar/filtrar por
        /// precio ignoraba las ofertas y no coincidía con lo que se ve.
        /// </summary>
        private static Expression<Func<Producto, decimal>> PrecioEfectivo(DateTime now) => p =>
            p.Ofertas
                .Where(o => o.Activa && o.FechaInicio <= now && o.FechaFin >= now && o.Alcance != Oferta.AlcanceVariante)
                .OrderByDescending(o => o.OfertaId)
                .Select(o => o.PorcentajeDescuento > 0
                    ? (decimal?)((p.Variantes.Any(v => v.Activa)
                            ? p.Variantes.Where(v => v.Activa).Min(v => v.Precio)
                            : (p.PrecioBase ?? 0)) * (1 - o.PorcentajeDescuento!.Value / 100m))
                    : (o.PrecioOferta > 0 && p.Variantes.Count(v => v.Activa) <= 1 &&
                       o.PrecioOferta < (p.Variantes.Any(v => v.Activa)
                            ? p.Variantes.Where(v => v.Activa).Min(v => v.Precio)
                            : (p.PrecioBase ?? 0))
                        ? o.PrecioOferta
                        : (decimal?)null))
                .FirstOrDefault()
            ?? (p.Variantes.Any(v => v.Activa)
                ? p.Variantes.Where(v => v.Activa).Min(v => v.Precio)
                : (p.PrecioBase ?? 0));

        private static Expression<Func<Producto, bool>> CompararPrecio(DateTime now, decimal limite, bool mayorIgual)
        {
            var precio = PrecioEfectivo(now);
            var cuerpo = mayorIgual
                ? Expression.GreaterThanOrEqual(precio.Body, Expression.Constant(limite))
                : Expression.LessThanOrEqual(precio.Body, Expression.Constant(limite));
            return Expression.Lambda<Func<Producto, bool>>(cuerpo, precio.Parameters);
        }

        private static List<(string Slug, List<string> Valores)> ParseAtributoFiltros(List<string>? raw)
        {
            if (raw is not { Count: > 0 }) return new List<(string, List<string>)>();

            return raw
                .Select(x => x?.Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x) && x!.Contains(':'))
                .Select(x =>
                {
                    var i = x!.IndexOf(':');
                    return (Slug: x[..i].Trim().ToLowerInvariant(), Valor: x[(i + 1)..].Trim().ToLowerInvariant());
                })
                .Where(x => x.Slug.Length > 0 && x.Valor.Length > 0)
                .GroupBy(x => x.Slug)
                .Select(g => (g.Key, g.Select(x => x.Valor).Distinct().ToList()))
                .ToList();
        }

        private static IQueryable<Producto> AplicarFiltrosAtributo(
            IQueryable<Producto> query,
            List<(string Slug, List<string> Valores)> filtros,
            string? excluirSlug = null)
        {
            foreach (var filtro in filtros)
            {
                if (excluirSlug != null && string.Equals(filtro.Slug, excluirSlug, StringComparison.OrdinalIgnoreCase))
                    continue;
                var slug = filtro.Slug;
                var valores = filtro.Valores;
                query = query.Where(p =>
                    p.AtributosValor.Any(av =>
                        av.AtributoValor.Atributo.Slug == slug &&
                        valores.Contains(av.AtributoValor.Slug))
                    || p.Variantes.Any(v =>
                        v.Activa &&
                        v.AtributosValor.Any(av =>
                            av.AtributoValor.Atributo.Slug == slug &&
                            valores.Contains(av.AtributoValor.Slug))));
            }
            return query;
        }

        private async Task<List<int>> ObtenerCategoriaConDescendientesAsync(int categoriaId)
        {
            var set = await ObtenerCategoriasConDescendientesAsync(new[] { categoriaId });
            return set.ToList();
        }

        private async Task<HashSet<int>> ObtenerCategoriasConDescendientesAsync(IEnumerable<int> categoriaIds)
        {
            const string cacheKey = "todas_categorias_jerarquia_v3";
            var jerarquia = await _cache.GetOrCreateAsync(cacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
                return await _context.Categorias.AsNoTracking()
                    .Select(c => new CategoriaNodoId
                    {
                        CategoriaId = c.CategoriaId,
                        CategoriaPadreId = c.CategoriaPadreId,
                    })
                    .ToListAsync();
            }) ?? new List<CategoriaNodoId>();

            var resultado = new HashSet<int>();
            foreach (var categoriaId in categoriaIds.Distinct())
            {
                if (!resultado.Add(categoriaId)) continue;
                var pendientes = new Queue<int>();
                pendientes.Enqueue(categoriaId);
                while (pendientes.Count > 0)
                {
                    var actual = pendientes.Dequeue();
                    foreach (var h in jerarquia.Where(c => c.CategoriaPadreId == actual).Select(c => c.CategoriaId))
                    {
                        if (resultado.Add(h))
                            pendientes.Enqueue(h);
                    }
                }
            }
            return resultado;
        }

        private sealed class CategoriaNodoId
        {
            public int CategoriaId { get; set; }
            public int? CategoriaPadreId { get; set; }
        }

        private async Task<HashSet<int>> ObtenerCategoriasConAncestrosAsync(IEnumerable<int> categoriaIds)
        {
            const string cacheKey = "todas_categorias_jerarquia_v3";
            var jerarquia = await _cache.GetOrCreateAsync(cacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
                return await _context.Categorias.AsNoTracking()
                    .Select(c => new CategoriaNodoId
                    {
                        CategoriaId = c.CategoriaId,
                        CategoriaPadreId = c.CategoriaPadreId,
                    })
                    .ToListAsync();
            }) ?? new List<CategoriaNodoId>();

            var porId = jerarquia.ToDictionary(c => c.CategoriaId);
            var resultado = new HashSet<int>();
            foreach (var categoriaId in categoriaIds.Distinct())
            {
                var actual = categoriaId;
                while (resultado.Add(actual) && porId.TryGetValue(actual, out var nodo) && nodo.CategoriaPadreId is int padre)
                    actual = padre;
            }
            return resultado;
        }

        private async Task<List<FacetaAtributoDto>> ObtenerFacetasAtributoAsync(
            IQueryable<Producto> queryConFiltros,
            FiltrosCatalogoDto filtros)
        {
            var idsCategoria = new List<int>();
            if (filtros.CategoriaIds is { Count: > 0 })
                idsCategoria.AddRange(filtros.CategoriaIds);
            else if (filtros.CategoriaId.HasValue)
                idsCategoria.Add(filtros.CategoriaId.Value);

            IQueryable<Atributo> atributosQuery = _context.Atributos.AsNoTracking()
                .Where(a => a.Activo && a.UsarEnFiltro);

            if (idsCategoria.Count > 0)
            {
                var ids = await ObtenerCategoriasConDescendientesAsync(idsCategoria);
                ids.UnionWith(await ObtenerCategoriasConAncestrosAsync(idsCategoria));
                atributosQuery = atributosQuery.Where(a =>
                    a.Categorias.Any(ca => ids.Contains(ca.CategoriaId)));
            }

            var atributos = await atributosQuery
                .Include(a => a.Valores.Where(v => v.Activo))
                .OrderBy(a => a.Orden).ThenBy(a => a.Nombre)
                .ToListAsync();
            if (atributos.Count == 0)
                return new List<FacetaAtributoDto>();

            var productoIds = queryConFiltros.Select(p => p.ProductoId);
            var atributoIds = atributos.Select(a => a.AtributoId).ToList();
            var seleccionados = ParseAtributoFiltros(filtros.AtributoFiltros)
                .ToDictionary(x => x.Slug, x => x.Valores.ToHashSet(), StringComparer.OrdinalIgnoreCase);

            var conteosProducto = await _context.ProductoAtributosValor.AsNoTracking()
                .Where(pv => productoIds.Contains(pv.ProductoId)
                    && atributoIds.Contains(pv.AtributoValor.AtributoId)
                    && pv.AtributoValor.Activo)
                .GroupBy(pv => pv.AtributoValorId)
                .Select(g => new { AtributoValorId = g.Key, Total = g.Select(x => x.ProductoId).Distinct().Count() })
                .ToDictionaryAsync(x => x.AtributoValorId, x => x.Total);

            var conteosVariante = await _context.VarianteAtributosValor.AsNoTracking()
                .Where(vv => vv.Variante.Activa
                    && productoIds.Contains(vv.Variante.ProductoId)
                    && atributoIds.Contains(vv.AtributoValor.AtributoId)
                    && vv.AtributoValor.Activo)
                .GroupBy(vv => vv.AtributoValorId)
                .Select(g => new { AtributoValorId = g.Key, Total = g.Select(x => x.Variante.ProductoId).Distinct().Count() })
                .ToDictionaryAsync(x => x.AtributoValorId, x => x.Total);

            var facetas = new List<FacetaAtributoDto>();
            foreach (var atributo in atributos)
            {
                seleccionados.TryGetValue(atributo.Slug, out var valoresSel);
                var valores = atributo.Valores
                    .OrderBy(v => v.Orden).ThenBy(v => v.Valor)
                    .Select(v =>
                    {
                        conteosProducto.TryGetValue(v.AtributoValorId, out var deProducto);
                        conteosVariante.TryGetValue(v.AtributoValorId, out var deVariante);
                        return new FacetaAtributoValorDto
                        {
                            Slug = v.Slug,
                            Nombre = v.Valor,
                            CodigoHex = v.CodigoHex,
                            Total = Math.Max(deProducto, deVariante),
                            Seleccionado = valoresSel?.Contains(v.Slug) == true
                        };
                    })
                    .Where(v => v.Total > 0 || v.Seleccionado)
                    .ToList();

                if (valores.Count == 0) continue;
                facetas.Add(new FacetaAtributoDto
                {
                    Slug = atributo.Slug,
                    Nombre = atributo.Nombre,
                    Tipo = atributo.Tipo,
                    Nivel = atributo.Nivel,
                    Valores = valores
                });
            }

            return facetas;
        }

        private async Task<Dictionary<int, List<Oferta>>> ObtenerOfertasVigentesAsync(List<int> productosIds)
        {
            if (productosIds.Count == 0) return new Dictionary<int, List<Oferta>>();
            var now = DateTime.UtcNow;
            var ofertas = await _context.Ofertas
                .AsNoTracking()
                .Include(o => o.VariantesEnlazadas)
                .Where(o => productosIds.Contains(o.ProductoId) &&
                            o.Activa && o.FechaInicio <= now && o.FechaFin >= now)
                .OrderByDescending(o => o.OfertaId)
                .ToListAsync();
            return ofertas.GroupBy(o => o.ProductoId).ToDictionary(g => g.Key, g => g.ToList());
        }

        private static ProductoListadoDto MapearAListadoDto(Producto p, Dictionary<int, List<Oferta>> ofertas)
        {
            var imgPrincipal = p.Imagenes.FirstOrDefault(i => i.EsPrincipal)?.Url
                             ?? p.Imagenes.OrderBy(i => i.Orden).FirstOrDefault()?.Url;

            ofertas.TryGetValue(p.ProductoId, out var ofertasProducto);
            var tieneStock = p.Tipo == TipoProducto.Patron ||
                             p.Variantes.Any(v => v.Stock != null && v.Stock.CantidadDisponible > 0);

            // Precio de catálogo = variante más barata (el listado muestra "Desde").
            var variantePorDefecto = p.ObtenerVariantePorDefecto();
            var precioVariantePorDefecto = variantePorDefecto?.Precio ?? p.PrecioBase ?? 0;
            var soloUnaVariante = p.Variantes.Count(v => v.Activa) <= 1;
            var oferta = PrecioOfertaUtil.Elegir(ofertasProducto, variantePorDefecto?.VarianteId);
            var precioCalc = PrecioOfertaUtil.Calcular(
                precioVariantePorDefecto, oferta, soloUnaVariante);

            return new ProductoListadoDto
            {
                ProductoId = p.ProductoId,
                Nombre = p.Nombre,
                Slug = p.Slug,
                DescripcionCorta = p.DescripcionCorta,
                ImagenPrincipalUrl = imgPrincipal,
                VendedorId = p.VendedorId,
                NombreTienda = p.Vendedor.NombreTienda,
                SlugTienda = p.Vendedor.SlugTienda,
                CategoriaId = p.CategoriaId,
                NombreCategoria = p.Categoria.Nombre,
                // PrecioBase = precio de la variante por defecto (para tachado si hay oferta).
                PrecioBase = precioVariantePorDefecto,
                TieneVariantes = p.TieneVariantesComprables(),
                VarianteIdDefecto = variantePorDefecto?.VarianteId,
                // PrecioOferta = precio final aplicando el % a la variante por defecto.
                PrecioOferta = precioCalc.TieneDescuento ? precioCalc.PrecioActual : (decimal?)null,
                PorcentajeDescuento = precioCalc.PorcentajeDescuento,
                TieneOferta = precioCalc.TieneDescuento,
                Tipo = new EnumeracionDto { Id = (int)p.Tipo, Nombre = p.Tipo.ToString() },
                CalificacionPromedio = p.CalificacionPromedio,
                TotalResenas = p.TotalResenas,
                TieneStock = tieneStock,
                FechaPublicacion = p.FechaPublicacion
            };
        }

        public async Task<ResultadoOperacion<FacetasCatalogoDto>> FacetasAsync(FiltrosCatalogoDto filtros)
        {
            try
            {
                var now = DateTime.UtcNow;
                var query = _context.Productos.AsNoTracking()
                    .Where(p => p.Estado == TipoEstadoProducto.Activo &&
                                (p.MotivoPausaAdmin == null || p.MotivoPausaAdmin == "") &&
                                p.Vendedor.Estado == TipoEstadoVendedor.Activo)
                    .DondeVendedorTienePlanActivo(_context, now);

                // Misma restricción que el listado (oferta, outlet, patrón, precio, categoría).
                // La tienda no se filtra aquí: cada número es cuántos productos de esa tienda
                // entran en la página actual, y al marcarla coincide con el total de artículos.
                query = await AplicarFiltrosPublicosAsync(query, filtros, now, filtrarPorTienda: false);

                var tiendas = await query
                    .GroupBy(p => new { p.VendedorId, p.Vendedor.NombreTienda })
                    .Select(g => new FacetaTiendaDto
                    {
                        VendedorId = g.Key.VendedorId,
                        Nombre = g.Key.NombreTienda,
                        Total = g.Count()
                    })
                    .OrderBy(t => t.Nombre)
                    .ToListAsync();

                var atributos = await ObtenerFacetasAtributoAsync(query, filtros);

                return ResultadoOperacion<FacetasCatalogoDto>.SetExito(new FacetasCatalogoDto
                {
                    Tiendas = tiendas,
                    Atributos = atributos
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error calculando facetas del catálogo.");
                return ResultadoOperacion<FacetasCatalogoDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }
    }
}
