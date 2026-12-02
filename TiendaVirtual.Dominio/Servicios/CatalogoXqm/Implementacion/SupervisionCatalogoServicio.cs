using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Modelo.CatalogoXqm;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.CatalogoXqm;

namespace TiendaVirtual.Dominio.Servicios.CatalogoXqm.Implementacion
{
    public class SupervisionCatalogoServicio : ISupervisionCatalogoServicio
    {
        private readonly TiendaVirtualDbContext _context;
        private readonly ILogger<SupervisionCatalogoServicio> _logger;

        public SupervisionCatalogoServicio(TiendaVirtualDbContext context, ILogger<SupervisionCatalogoServicio> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<ResultadoOperacion<List<OfertaAdminListadoDto>>> ListarOfertasAsync()
        {
            try
            {
                var now = DateTime.UtcNow;
                var ofertas = await _context.Ofertas.AsNoTracking()
                    .Include(o => o.Producto).ThenInclude(p => p.Vendedor)
                    .OrderByDescending(o => o.OfertaId)
                    .Take(500)
                    .ToListAsync();

                var items = ofertas.Select(o => new OfertaAdminListadoDto
                {
                    OfertaId = o.OfertaId,
                    ProductoId = o.ProductoId,
                    NombreProducto = o.Producto.Nombre,
                    NombreTienda = o.Producto.Vendedor.NombreTienda,
                    Nombre = o.Nombre,
                    Alcance = string.IsNullOrWhiteSpace(o.Alcance) ? "producto" : o.Alcance,
                    PorcentajeDescuento = o.PorcentajeDescuento,
                    FechaInicio = o.FechaInicio,
                    FechaFin = o.FechaFin,
                    Activa = o.Activa,
                    Vigente = o.Activa && o.FechaInicio <= now && o.FechaFin >= now
                }).ToList();

                return ResultadoOperacion<List<OfertaAdminListadoDto>>.SetExito(items);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al listar ofertas de administración");
                return ResultadoOperacion<List<OfertaAdminListadoDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<bool>> CambiarOfertaActivaAsync(int ofertaId, bool activa)
        {
            try
            {
                var oferta = await _context.Ofertas.FirstOrDefaultAsync(o => o.OfertaId == ofertaId);
                if (oferta == null) return ResultadoOperacion<bool>.SetError("Oferta no encontrada.");
                oferta.Activa = activa;
                await _context.SaveChangesAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cambiar oferta");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<List<InventarioAdminDto>>> ListarInventarioAsync()
        {
            try
            {
                var variantes = await _context.VariantesProducto.AsNoTracking()
                    .Include(v => v.Producto).ThenInclude(p => p.Vendedor)
                    .Include(v => v.Stock)
                    .Where(v => v.Producto.Tipo != TipoProducto.Patron)
                    .OrderBy(v => v.Producto.Nombre)
                    .ThenBy(v => v.VarianteId)
                    .Take(500)
                    .ToListAsync();

                var items = variantes.Select(v => new InventarioAdminDto
                {
                    VarianteId = v.VarianteId,
                    ProductoId = v.ProductoId,
                    NombreProducto = v.Producto.Nombre,
                    NombreTienda = v.Producto.Vendedor.NombreTienda,
                    NombreVariante = v.Nombre,
                    Sku = v.Sku,
                    Precio = v.Precio,
                    CantidadDisponible = v.Stock?.CantidadDisponible ?? 0,
                    CantidadReservada = v.Stock?.CantidadReservada ?? 0,
                    UmbralStockBajo = v.Stock?.UmbralStockBajo ?? 0,
                    Activa = v.Activa,
                    EsPatron = false
                }).ToList();

                return ResultadoOperacion<List<InventarioAdminDto>>.SetExito(items);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al listar inventario");
                return ResultadoOperacion<List<InventarioAdminDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<InventarioAdminDto>> AjustarInventarioAsync(int varianteId, AjustarInventarioDto dto)
        {
            try
            {
                if (dto.CantidadDisponible < 0 || dto.UmbralStockBajo < 0)
                    return ResultadoOperacion<InventarioAdminDto>.SetError("Las cantidades no pueden ser negativas.");

                var variante = await _context.VariantesProducto
                    .Include(v => v.Producto).ThenInclude(p => p.Vendedor)
                    .Include(v => v.Stock)
                    .FirstOrDefaultAsync(v => v.VarianteId == varianteId);
                if (variante == null) return ResultadoOperacion<InventarioAdminDto>.SetError("Variante no encontrada.");
                if (variante.Producto.Tipo == TipoProducto.Patron)
                    return ResultadoOperacion<InventarioAdminDto>.SetError("Los patrones no llevan stock.");
                if (variante.Stock == null)
                    return ResultadoOperacion<InventarioAdminDto>.SetError("Esta variante no tiene registro de stock.");
                // En este modelo "disponible" ya excluye lo reservado por pedidos
                // pendientes de pago (se descuenta al reservar), así que solo debe ser ≥ 0.
                if (dto.CantidadDisponible < 0 || dto.UmbralStockBajo < 0)
                    return ResultadoOperacion<InventarioAdminDto>.SetError("El stock y el umbral no pueden ser negativos.");

                variante.Stock.CantidadDisponible = dto.CantidadDisponible;
                variante.Stock.UmbralStockBajo = dto.UmbralStockBajo;
                await _context.SaveChangesAsync();

                return ResultadoOperacion<InventarioAdminDto>.SetExito(new InventarioAdminDto
                {
                    VarianteId = variante.VarianteId,
                    ProductoId = variante.ProductoId,
                    NombreProducto = variante.Producto.Nombre,
                    NombreTienda = variante.Producto.Vendedor.NombreTienda,
                    NombreVariante = variante.Nombre,
                    Sku = variante.Sku,
                    Precio = variante.Precio,
                    CantidadDisponible = variante.Stock.CantidadDisponible,
                    CantidadReservada = variante.Stock.CantidadReservada,
                    UmbralStockBajo = variante.Stock.UmbralStockBajo,
                    Activa = variante.Activa,
                    EsPatron = false
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al ajustar inventario");
                return ResultadoOperacion<InventarioAdminDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<int>> CrearProductoAsync(CrearProductoAdminDto dto)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(dto.Nombre))
                    return ResultadoOperacion<int>.SetError("Escribe el nombre del producto.");
                if (dto.Precio <= 0)
                    return ResultadoOperacion<int>.SetError("Indica el precio de la variante.");
                if (dto.Stock < 0)
                    return ResultadoOperacion<int>.SetError("El stock no puede ser negativo.");

                var tienda = await _context.Vendedores.AsNoTracking()
                    .FirstOrDefaultAsync(v => v.VendedorId == dto.VendedorId);
                if (tienda == null)
                    return ResultadoOperacion<int>.SetError("Elige la tienda.");
                if (!await _context.Categorias.AnyAsync(c => c.CategoriaId == dto.CategoriaId && c.Activa))
                    return ResultadoOperacion<int>.SetError("Elige una categoría activa.");

                var baseSlug = string.IsNullOrWhiteSpace(dto.Slug) ? dto.Nombre : dto.Slug;
                var slug = Slug(baseSlug + "-" + tienda.SlugTienda);
                if (await _context.Productos.AnyAsync(p => p.Slug == slug))
                    slug = slug + "-" + Guid.NewGuid().ToString("N")[..4];

                var activo = dto.Activo;
                var producto = new Producto
                {
                    VendedorId = tienda.VendedorId,
                    CategoriaId = dto.CategoriaId,
                    Nombre = dto.Nombre.Trim(),
                    Slug = slug,
                    Descripcion = string.IsNullOrWhiteSpace(dto.Descripcion) ? null : dto.Descripcion.Trim(),
                    DescripcionCorta = string.IsNullOrWhiteSpace(dto.DescripcionCorta) ? null : dto.DescripcionCorta.Trim(),
                    MetaTitulo = string.IsNullOrWhiteSpace(dto.MetaTitulo) ? null : dto.MetaTitulo.Trim(),
                    MetaDescripcion = string.IsNullOrWhiteSpace(dto.MetaDescripcion) ? null : dto.MetaDescripcion.Trim(),
                    TieneVariantes = false,
                    PrecioBase = dto.Precio,
                    Estado = activo ? TipoEstadoProducto.Activo : TipoEstadoProducto.Borrador,
                    Tipo = TipoProducto.Fisico,
                    FechaPublicacion = activo ? DateTime.UtcNow : null,
                    Vistas = 0,
                    Ventas = 0,
                    CalificacionPromedio = 0,
                    TotalResenas = 0
                };
                _context.Productos.Add(producto);
                await _context.SaveChangesAsync();

                var variante = new VarianteProducto
                {
                    ProductoId = producto.ProductoId,
                    Nombre = "Única",
                    Precio = dto.Precio,
                    Activa = true
                };
                _context.VariantesProducto.Add(variante);
                await _context.SaveChangesAsync();
                _context.Stocks.Add(new Stock
                {
                    VarianteId = variante.VarianteId,
                    CantidadDisponible = dto.Stock,
                    CantidadReservada = 0,
                    UmbralStockBajo = 2
                });
                await _context.SaveChangesAsync();
                return ResultadoOperacion<int>.SetExito(producto.ProductoId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al crear producto desde el administrador");
                return ResultadoOperacion<int>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        private static string Slug(string texto)
        {
            var limpio = texto.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (var c in limpio)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                sb.Append(c);
            }
            var s = Regex.Replace(sb.ToString(), @"[^a-z0-9]+", "-").Trim('-');
            return s.Length > 180 ? s[..180] : s;
        }
    }
}
