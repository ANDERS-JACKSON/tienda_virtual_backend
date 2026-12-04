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
using TiendaVirtual.Dominio.Modelo.VendedorXqm;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.CatalogoXqm;
using TiendaVirtual.Intercambio.Dto.Sistema;
using TiendaVirtual.Dominio.Servicios.SoporteXqm;
using TiendaVirtual.Dominio.Servicios.SuscripcionXqm.Implementacion;
using TiendaVirtual.Dominio.Utilidad;

namespace TiendaVirtual.Dominio.Servicios.CatalogoXqm.Implementacion
{
    public partial class ProductoServicio : IProductoServicio
    {
        protected readonly TiendaVirtualDbContext _context;
        private readonly ILogger<ProductoServicio> _logger;
        private readonly INotificacionServicio _notificacionServicio;
        private readonly IProductoDestacadoServicio _destacadosServicio;

        public ProductoServicio(
            TiendaVirtualDbContext context,
            INotificacionServicio notificacionServicio,
            IProductoDestacadoServicio destacadosServicio,
            ILogger<ProductoServicio> logger)
        {
            _logger = logger;
            _context = context;
            _notificacionServicio = notificacionServicio;
            _destacadosServicio = destacadosServicio;
        }

        // ─────────────────────────────────────────────────────
        // LISTADO Y DETALLE (vendedor)
        // ─────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<PaginacionRespuestaDto<ProductoDto>>> ListarMisProductosAsync(
            Guid usuarioId, int pagina, int tamanioPagina, int? estado = null, string? busqueda = null)
        {
            try
            {
                pagina = Math.Max(1, pagina);
                tamanioPagina = Math.Clamp(tamanioPagina, 1, 50);

                var vendedor = await ObtenerVendedorAsync(usuarioId);
                if (vendedor == null)
                    return ResultadoOperacion<PaginacionRespuestaDto<ProductoDto>>.SetError(
                        "No tienes perfil de vendedor.");

                var query = _context.Productos
                    .AsSplitQuery()
                    .Include(p => p.Categoria)
                    .Include(p => p.Variantes).ThenInclude(v => v.Stock)
                    .Include(p => p.Variantes).ThenInclude(v => v.AtributosValor)
                    .Include(p => p.Imagenes)
                    .Include(p => p.Ofertas).ThenInclude(o => o.VariantesEnlazadas)
                    .AsNoTracking()
                    .Where(p => p.VendedorId == vendedor.VendedorId);

                if (estado is >= 1 and <= 3)
                    query = query.Where(p => (int)p.Estado == estado.Value);

                if (!string.IsNullOrWhiteSpace(busqueda))
                {
                    var q = busqueda.Trim().ToLower();
                    query = query.Where(p =>
                        p.Nombre.ToLower().Contains(q) ||
                        p.Categoria.Nombre.ToLower().Contains(q) ||
                        p.Variantes.Any(v => v.Sku != null && v.Sku.ToLower().Contains(q)));
                }

                var total = await query.CountAsync();
                var productos = await query
                    .OrderByDescending(p => p.ProductoId)
                    .Skip((pagina - 1) * tamanioPagina)
                    .Take(tamanioPagina)
                    .ToListAsync();

                var respuesta = new PaginacionRespuestaDto<ProductoDto>
                {
                    Items = productos.Select(p => p.ToDto()).ToList(),
                    Pagina = pagina,
                    TamanioPagina = tamanioPagina,
                    TotalRegistros = total,
                    HayMas = pagina * tamanioPagina < total
                };

                return ResultadoOperacion<PaginacionRespuestaDto<ProductoDto>>.SetExito(respuesta);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ProductoServicio.ListarMisProductosAsync");
                return ResultadoOperacion<PaginacionRespuestaDto<ProductoDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<ProductoDto>> ObtenerMiProductoAsync(Guid usuarioId, int productoId)
        {
            try
            {
                var vendedor = await ObtenerVendedorAsync(usuarioId);
                if (vendedor == null)
                    return ResultadoOperacion<ProductoDto>.SetError("No tienes perfil de vendedor.");

                var producto = await CargarProductoCompletoAsync(productoId);
                if (producto == null || producto.VendedorId != vendedor.VendedorId)
                    return ResultadoOperacion<ProductoDto>.SetError("Producto no encontrado.");

                return ResultadoOperacion<ProductoDto>.SetExito(producto.ToDto());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ProductoServicio.ObtenerMiProductoAsync");
                return ResultadoOperacion<ProductoDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────
        // CRUD del producto
        // ─────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<ProductoDto>> CrearAsync(Guid usuarioId, CrearProductoDto dto)
        {
            using var trx = await _context.Database.BeginTransactionAsync();
            try
            {
                if (dto == null) return ResultadoOperacion<ProductoDto>.SetError("El DTO es nulo.");

                var vendedor = await ObtenerVendedorAsync(usuarioId);
                if (vendedor == null)
                    return ResultadoOperacion<ProductoDto>.SetError("No tienes perfil de vendedor.");

                var elegibilidad = await ElegibilidadCreacionProductoHelper.EvaluarAsync(_context, vendedor);
                if (!elegibilidad.PuedeCrearProducto)
                    return ResultadoOperacion<ProductoDto>.SetError(elegibilidad.Mensaje);

                if (!await _context.Categorias.AnyAsync(c => c.CategoriaId == dto.CategoriaId && c.Activa))
                    return ResultadoOperacion<ProductoDto>.SetError("La categoría no existe o está inactiva.");

                var tipo = (TipoProducto)dto.Tipo.Id;

                // Validación del tipo PATRÓN: una sola SKU, sin material ni medidas.
                if (tipo == TipoProducto.Patron)
                {
                    if (!vendedor.VendePatrones)
                        return ResultadoOperacion<ProductoDto>.SetError(
                            "Tu cuenta no tiene permitido vender patrones. Solicítalo al administrador.");
                    if (string.IsNullOrWhiteSpace(dto.ArchivoPatronUrl))
                        return ResultadoOperacion<ProductoDto>.SetError(
                            "Un producto de tipo PATRÓN debe tener un archivo PDF.");
                    dto.TieneVariantes = false;
                    dto.Material = null;
                    dto.Dimensiones = null;
                    dto.DiasElaboracion = null;
                }

                // Validación de precio
                if (!dto.TieneVariantes && (dto.PrecioBase == null || dto.PrecioBase <= 0))
                    return ResultadoOperacion<ProductoDto>.SetError(
                        "Indica el precio de la variante.");

                if (dto.TieneVariantes && (dto.Variantes == null || dto.Variantes.Count == 0))
                    return ResultadoOperacion<ProductoDto>.SetError(
                        "Si el producto tiene variantes, debes agregar al menos una.");

                // Validación de límite de imágenes (antes de crear nada en BD)
                var cantidadVariantes = dto.TieneVariantes
                    ? dto.Variantes?.Count ?? 0
                    : 1;
                var limiteImagenes = LimiteImagenesPorVariantes(cantidadVariantes);
                var cantidadImagenesNuevas = dto.Imagenes?.Select(i => i.Url?.Trim()).Distinct().Count() ?? 0;
                if (dto.Imagenes == null || dto.Imagenes.Count < MinImagenesProducto || cantidadImagenesNuevas < MinImagenesProducto)
                    return ResultadoOperacion<ProductoDto>.SetError(
                        $"Agrega al menos {MinImagenesProducto} imágenes distintas del producto.");
                if (dto.Imagenes.Count > limiteImagenes)
                    return ResultadoOperacion<ProductoDto>.SetError(
                        $"Máximo {limiteImagenes} imágenes por producto.");

                if (!IdentificadorMedia.EsArchivoPatronValidoOVacio(dto.ArchivoPatronUrl))
                    return ResultadoOperacion<ProductoDto>.SetError(IdentificadorMedia.MensajeErrorPatron);
                if (dto.Imagenes != null && dto.Imagenes.Any(i => !IdentificadorMedia.EsValido(i.Url)))
                    return ResultadoOperacion<ProductoDto>.SetError(IdentificadorMedia.MensajeError);

                // Slug único por vendedor
                var slug = GenerarSlugProducto(dto.Nombre, vendedor.SlugTienda);
                if (await _context.Productos.AnyAsync(p => p.Slug == slug))
                    slug = $"{slug}-{Guid.NewGuid().ToString("N")[..6]}";

                var producto = new Producto
                {
                    VendedorId = vendedor.VendedorId,
                    CategoriaId = dto.CategoriaId,
                    Nombre = dto.Nombre.Trim(),
                    Slug = slug,
                    Descripcion = dto.Descripcion,
                    DescripcionCorta = dto.DescripcionCorta,
                    MetaTitulo = string.IsNullOrWhiteSpace(dto.MetaTitulo) ? null : dto.MetaTitulo.Trim(),
                    MetaDescripcion = string.IsNullOrWhiteSpace(dto.MetaDescripcion) ? null : dto.MetaDescripcion.Trim(),
                    Material = dto.Material,
                    Dimensiones = dto.Dimensiones,
                    TieneVariantes = dto.TieneVariantes,
                    PrecioBase = dto.PrecioBase,
                    DiasElaboracion = dto.DiasElaboracion,
                    Estado = TipoEstadoProducto.Borrador,
                    Tipo = tipo,
                    ArchivoPatronUrl = dto.ArchivoPatronUrl,
                    Vistas = 0,
                    Ventas = 0,
                    CalificacionPromedio = 0,
                    TotalResenas = 0
                };

                _context.Productos.Add(producto);
                await _context.SaveChangesAsync();

                // Imágenes
                foreach (var img in dto.Imagenes)
                {
                    _context.ImagenesProducto.Add(new ImagenProducto
                    {
                        ProductoId = producto.ProductoId,
                        Url = img.Url,
                        TextoAlt = img.TextoAlt,
                        Orden = img.Orden,
                        EsPrincipal = img.EsPrincipal
                    });
                }

                // Variantes con stock (solo si tiene variantes; sino, ignoramos lo enviado)
                if (dto.TieneVariantes)
                {
                    var variantes = new List<VarianteProducto>();
                    foreach (var v in dto.Variantes)
                    {
                        var datos = await ResolverDatosVarianteAsync(v.OpcionVarianteId, v.Nombre);
                        if (!datos.Ok)
                            return ResultadoOperacion<ProductoDto>.SetError(datos.Error!);

                        var variante = new VarianteProducto
                        {
                            ProductoId = producto.ProductoId,
                            Sku = v.Sku,
                            Nombre = datos.Nombre,
                            OpcionVarianteId = datos.OpcionVarianteId,
                            Precio = v.Precio,
                            PesoGramos = v.PesoGramos,
                            Atributos = v.Atributos,
                            Material = v.Material,
                            Dimensiones = v.Dimensiones,
                            DescripcionCorta = v.DescripcionCorta,
                            Activa = true
                        };
                        _context.VariantesProducto.Add(variante);
                        variantes.Add(variante);
                    }
                    await _context.SaveChangesAsync(); // UN solo save — EF asigna todos los IDs

                    for (int idx = 0; idx < variantes.Count; idx++)
                    {
                        _context.Stocks.Add(new Stock
                        {
                            VarianteId = variantes[idx].VarianteId,
                            CantidadDisponible = dto.Variantes[idx].CantidadInicial,
                            CantidadReservada = 0,
                            UmbralStockBajo = dto.Variantes[idx].UmbralStockBajo
                        });
                    }
                }
                else
                {
                    var defaultVariante = new VarianteProducto
                    {
                        ProductoId = producto.ProductoId,
                        Nombre = tipo == TipoProducto.Patron ? "Digital" : "Único",
                        Precio = dto.PrecioBase!.Value,
                        Activa = true
                    };
                    _context.VariantesProducto.Add(defaultVariante);
                    await _context.SaveChangesAsync();

                    // PATRÓN tiene stock infinito; físico usa CantidadInicial del DTO raíz
                    var cantidad = tipo == TipoProducto.Patron
                        ? 999999
                        : Math.Max(0, dto.CantidadInicial);

                    // Compatibilidad: el front puede enviar stock en variantes[0] sin cantidadInicial raíz
                    if (tipo != TipoProducto.Patron && cantidad == 0
                        && dto.Variantes is { Count: > 0 })
                    {
                        cantidad = Math.Max(0, dto.Variantes[0].CantidadInicial);
                    }

                    var umbral = dto.UmbralStockBajo > 0
                        ? dto.UmbralStockBajo
                        : dto.Variantes is { Count: > 0 } && dto.Variantes[0].UmbralStockBajo > 0
                            ? dto.Variantes[0].UmbralStockBajo
                            : 5;

                    _context.Stocks.Add(new Stock
                    {
                        VarianteId = defaultVariante.VarianteId,
                        CantidadDisponible = cantidad,
                        CantidadReservada = 0,
                        UmbralStockBajo = umbral
                    });
                }

                await _context.SaveChangesAsync();
                await SincronizarPrecioDesdeVariantesAsync(producto.ProductoId);
                await trx.CommitAsync();

                var completo = await CargarProductoCompletoAsync(producto.ProductoId);
                return ResultadoOperacion<ProductoDto>.SetExito(completo!.ToDto());
            }
            catch (Exception ex)
            {
                await trx.RollbackAsync();
                _logger.LogError(ex, "Error en ProductoServicio.CrearAsync");
                return ResultadoOperacion<ProductoDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<ProductoDto>> ActualizarAsync(
            Guid usuarioId, int productoId, ActualizarProductoDto dto)
        {
            try
            {
                if (dto == null) return ResultadoOperacion<ProductoDto>.SetError("El DTO es nulo.");

                var vendedor = await ObtenerVendedorAsync(usuarioId);
                if (vendedor == null) return ResultadoOperacion<ProductoDto>.SetError("No tienes perfil.");

                var producto = await _context.Productos.FirstOrDefaultAsync(p => p.ProductoId == productoId);
                if (producto == null || producto.VendedorId != vendedor.VendedorId)
                    return ResultadoOperacion<ProductoDto>.SetError("Producto no encontrado.");

                if (!await _context.Categorias.AnyAsync(c => c.CategoriaId == dto.CategoriaId && c.Activa))
                    return ResultadoOperacion<ProductoDto>.SetError("La categoría no existe o está inactiva.");

                if (producto.Tipo == TipoProducto.Patron && string.IsNullOrWhiteSpace(dto.ArchivoPatronUrl))
                    return ResultadoOperacion<ProductoDto>.SetError(
                        "Un producto de tipo PATRÓN debe tener un archivo PDF.");

                if (!IdentificadorMedia.EsArchivoPatronValidoOVacio(dto.ArchivoPatronUrl))
                    return ResultadoOperacion<ProductoDto>.SetError(IdentificadorMedia.MensajeErrorPatron);

                producto.CategoriaId = dto.CategoriaId;
                producto.Nombre = dto.Nombre.Trim();
                producto.Descripcion = dto.Descripcion;
                producto.DescripcionCorta = dto.DescripcionCorta;
                producto.MetaTitulo = string.IsNullOrWhiteSpace(dto.MetaTitulo) ? null : dto.MetaTitulo.Trim();
                producto.MetaDescripcion = string.IsNullOrWhiteSpace(dto.MetaDescripcion) ? null : dto.MetaDescripcion.Trim();
                producto.Material = producto.Tipo == TipoProducto.Patron ? null : dto.Material;
                producto.Dimensiones = producto.Tipo == TipoProducto.Patron ? null : dto.Dimensiones;
                producto.PrecioBase = dto.PrecioBase ?? producto.PrecioBase;
                producto.DiasElaboracion = producto.Tipo == TipoProducto.Patron ? null : dto.DiasElaboracion;
                producto.ArchivoPatronUrl = dto.ArchivoPatronUrl;

                await _context.SaveChangesAsync();
                var completo = await CargarProductoCompletoAsync(productoId);
                return ResultadoOperacion<ProductoDto>.SetExito(completo!.ToDto());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ProductoServicio.ActualizarAsync");
                return ResultadoOperacion<ProductoDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<bool>> EliminarAsync(Guid usuarioId, int productoId)
        {
            try
            {
                var vendedor = await ObtenerVendedorAsync(usuarioId);
                if (vendedor == null) return ResultadoOperacion<bool>.SetError("No tienes perfil.");

                var producto = await _context.Productos.FirstOrDefaultAsync(p => p.ProductoId == productoId);
                if (producto == null || producto.VendedorId != vendedor.VendedorId)
                    return ResultadoOperacion<bool>.SetError("Producto no encontrado.");

                // Soft delete: lo marcamos como pausado y desactivado, no lo borramos físicamente
                // porque puede tener órdenes históricas que lo referencian.
                producto.Estado = TipoEstadoProducto.Pausado;
                await _context.SaveChangesAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ProductoServicio.EliminarAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<bool>> PublicarAsync(Guid usuarioId, int productoId)
        {
            try
            {
                var vendedor = await ObtenerVendedorAsync(usuarioId);
                if (vendedor == null) return ResultadoOperacion<bool>.SetError("No tienes perfil.");

                var producto = await _context.Productos
                    .Include(p => p.Imagenes)
                    .Include(p => p.Variantes).ThenInclude(v => v.Stock)
                    .FirstOrDefaultAsync(p => p.ProductoId == productoId);

                if (producto == null || producto.VendedorId != vendedor.VendedorId)
                    return ResultadoOperacion<bool>.SetError("Producto no encontrado.");

                // Ocultado por administración: solo el admin puede restaurarlo.
                if (!string.IsNullOrEmpty(producto.MotivoPausaAdmin))
                    return ResultadoOperacion<bool>.SetError(
                        $"Este producto fue ocultado por administración ({producto.MotivoPausaAdmin}). Corrígelo y contacta a soporte para que lo revisen.");

                if (producto.Imagenes.Count < MinImagenesProducto)
                    return ResultadoOperacion<bool>.SetError(
                        $"Debes tener al menos {MinImagenesProducto} imágenes antes de publicar.");

                var planVigente = await LimiteProductosPlanHelper.ObtenerPlanVigenteAsync(
                    _context, vendedor.VendedorId, DateTime.UtcNow);
                if (planVigente == null)
                    return ResultadoOperacion<bool>.SetError(
                        "Tu plan no está activo. Completa el pago o reactiva tu suscripción en 'Planes' para publicar productos.");

                // Un borrador ya ocupa cupo; publicar un pausado lo vuelve a ocupar.
                if (planVigente.MaxProductos is int max &&
                    await LimiteProductosPlanHelper.ContarEnUsoAsync(_context, vendedor.VendedorId, producto.ProductoId) >= max)
                    return ResultadoOperacion<bool>.SetError(
                        LimiteProductosPlanHelper.MensajeLimiteAlcanzado(planVigente));

                if (producto.Tipo == TipoProducto.Fisico)
                {
                    var tieneStock = producto.Variantes.Any(v => v.Stock != null && v.Stock.CantidadDisponible > 0);
                    if (!tieneStock)
                        return ResultadoOperacion<bool>.SetError(
                            "Debes tener al menos una variante con stock disponible antes de publicar.");
                }

                producto.Estado = TipoEstadoProducto.Activo;
                if (producto.FechaPublicacion == null)
                    producto.FechaPublicacion = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ProductoServicio.PublicarAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<bool>> PausarAsync(Guid usuarioId, int productoId)
        {
            try
            {
                var vendedor = await ObtenerVendedorAsync(usuarioId);
                if (vendedor == null) return ResultadoOperacion<bool>.SetError("No tienes perfil.");

                var producto = await _context.Productos.FirstOrDefaultAsync(p => p.ProductoId == productoId);
                if (producto == null || producto.VendedorId != vendedor.VendedorId)
                    return ResultadoOperacion<bool>.SetError("Producto no encontrado.");

                producto.Estado = TipoEstadoProducto.Pausado;
                await _context.SaveChangesAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ProductoServicio.PausarAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────
        // VARIANTES
        // ─────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<VarianteProductoDto>> AgregarVarianteAsync(
            Guid usuarioId, int productoId, CrearVarianteDto dto)
        {
            using var trx = await _context.Database.BeginTransactionAsync();
            try
            {
                var producto = await ValidarPropiedadProductoAsync(usuarioId, productoId);
                if (producto == null) return ResultadoOperacion<VarianteProductoDto>.SetError("Producto no encontrado.");

                if (producto.Tipo == TipoProducto.Patron)
                    return ResultadoOperacion<VarianteProductoDto>.SetError(
                        "Un patrón digital no admite varias opciones.");

                var datos = await ResolverDatosVarianteAsync(dto.OpcionVarianteId, dto.Nombre);
                if (!datos.Ok)
                    return ResultadoOperacion<VarianteProductoDto>.SetError(datos.Error!);

                var variante = new VarianteProducto
                {
                    ProductoId = productoId,
                    Sku = dto.Sku,
                    Nombre = datos.Nombre,
                    OpcionVarianteId = datos.OpcionVarianteId,
                    Precio = dto.Precio,
                    PesoGramos = dto.PesoGramos,
                    Atributos = dto.Atributos,
                    Material = dto.Material,
                    Dimensiones = dto.Dimensiones,
                    DescripcionCorta = dto.DescripcionCorta,
                    Activa = true
                };
                _context.VariantesProducto.Add(variante);
                await _context.SaveChangesAsync();

                _context.Stocks.Add(new Stock
                {
                    VarianteId = variante.VarianteId,
                    CantidadDisponible = dto.CantidadInicial,
                    CantidadReservada = 0,
                    UmbralStockBajo = dto.UmbralStockBajo
                });
                await SincronizarAtributosVarianteAsync(variante.VarianteId, producto.CategoriaId, dto.AtributoValorIds);
                await _context.SaveChangesAsync();

                var activas = await _context.VariantesProducto
                    .CountAsync(v => v.ProductoId == productoId && v.Activa);
                if (activas >= 2)
                    producto.TieneVariantes = true;
                await SincronizarPrecioDesdeVariantesAsync(productoId);
                if (activas >= 2)
                {
                    await _context.SaveChangesAsync();
                }

                await trx.CommitAsync();

                var conStock = await _context.VariantesProducto
                    .Include(v => v.Stock)
                    .Include(v => v.AtributosValor)
                    .FirstAsync(v => v.VarianteId == variante.VarianteId);
                return ResultadoOperacion<VarianteProductoDto>.SetExito(conStock.ToDto());
            }
            catch (Exception ex)
            {
                await trx.RollbackAsync();
                _logger.LogError(ex, "Error en ProductoServicio.AgregarVarianteAsync");
                return ResultadoOperacion<VarianteProductoDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<VarianteProductoDto>> ActualizarVarianteAsync(
            Guid usuarioId, int varianteId, ActualizarVarianteDto dto)
        {
            try
            {
                var variante = await _context.VariantesProducto
                    .Include(v => v.Stock)
                    .Include(v => v.Producto)
                    .Include(v => v.AtributosValor)
                    .FirstOrDefaultAsync(v => v.VarianteId == varianteId);
                if (variante == null) return ResultadoOperacion<VarianteProductoDto>.SetError("Variante no encontrada.");

                var vendedor = await ObtenerVendedorAsync(usuarioId);
                if (vendedor == null || variante.Producto.VendedorId != vendedor.VendedorId)
                    return ResultadoOperacion<VarianteProductoDto>.SetError("No tienes permiso sobre esta variante.");

                var datos = await ResolverDatosVarianteAsync(dto.OpcionVarianteId, dto.Nombre);
                if (!datos.Ok)
                    return ResultadoOperacion<VarianteProductoDto>.SetError(datos.Error!);

                variante.Sku = dto.Sku;
                variante.Nombre = datos.Nombre;
                variante.OpcionVarianteId = datos.OpcionVarianteId;
                variante.Precio = dto.Precio;
                variante.PesoGramos = dto.PesoGramos;
                variante.Atributos = dto.Atributos;
                variante.Material = dto.Material;
                variante.Dimensiones = dto.Dimensiones;
                variante.DescripcionCorta = dto.DescripcionCorta;
                variante.Activa = dto.Activa;
                await SincronizarAtributosVarianteAsync(variante.VarianteId, variante.Producto.CategoriaId, dto.AtributoValorIds);

                await SincronizarPrecioDesdeVariantesAsync(variante.ProductoId);
                return ResultadoOperacion<VarianteProductoDto>.SetExito(variante.ToDto());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ProductoServicio.ActualizarVarianteAsync");
                return ResultadoOperacion<VarianteProductoDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<bool>> EliminarVarianteAsync(Guid usuarioId, int varianteId)
        {
            using var trx = await _context.Database.BeginTransactionAsync();
            try
            {
                var variante = await _context.VariantesProducto
                    .Include(v => v.Producto)
                    .FirstOrDefaultAsync(v => v.VarianteId == varianteId);
                if (variante == null) return ResultadoOperacion<bool>.SetError("Variante no encontrada.");

                var vendedor = await ObtenerVendedorAsync(usuarioId);
                if (vendedor == null || variante.Producto.VendedorId != vendedor.VendedorId)
                    return ResultadoOperacion<bool>.SetError("No tienes permiso.");

                variante.Activa = false; // soft delete

                var producto = variante.Producto;
                var restantes = await _context.VariantesProducto
                    .Where(v => v.ProductoId == producto.ProductoId && v.Activa && v.VarianteId != varianteId)
                    .ToListAsync();

                if (restantes.Count <= 1)
                    producto.TieneVariantes = false;

                await _context.SaveChangesAsync();
                await SincronizarPrecioDesdeVariantesAsync(producto.ProductoId);
                await trx.CommitAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                await trx.RollbackAsync();
                _logger.LogError(ex, "Error en ProductoServicio.EliminarVarianteAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<VarianteProductoDto>> ActualizarStockAsync(
            Guid usuarioId, int varianteId, ActualizarStockDto dto)
        {
            try
            {
                var variante = await _context.VariantesProducto
                    .Include(v => v.Stock)
                    .Include(v => v.Producto)
                    .FirstOrDefaultAsync(v => v.VarianteId == varianteId);
                if (variante == null) return ResultadoOperacion<VarianteProductoDto>.SetError("Variante no encontrada.");

                var vendedor = await ObtenerVendedorAsync(usuarioId);
                if (vendedor == null || variante.Producto.VendedorId != vendedor.VendedorId)
                    return ResultadoOperacion<VarianteProductoDto>.SetError("No tienes permiso.");

                if (variante.Stock == null)
                {
                    _context.Stocks.Add(new Stock
                    {
                        VarianteId = varianteId,
                        CantidadDisponible = dto.CantidadDisponible,
                        CantidadReservada = 0,
                        UmbralStockBajo = dto.UmbralStockBajo
                    });
                }
                else
                {
                    variante.Stock.CantidadDisponible = dto.CantidadDisponible;
                    variante.Stock.UmbralStockBajo = dto.UmbralStockBajo;
                }

                await _context.SaveChangesAsync();
                var actualizada = await _context.VariantesProducto.Include(v => v.Stock)
                    .FirstAsync(v => v.VarianteId == varianteId);
                return ResultadoOperacion<VarianteProductoDto>.SetExito(actualizada.ToDto());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ProductoServicio.ActualizarStockAsync");
                return ResultadoOperacion<VarianteProductoDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────
        // IMÁGENES
        // ─────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<ImagenProductoDto>> AgregarImagenAsync(
            Guid usuarioId, int productoId, CrearImagenDto dto)
        {
            using var trx = await _context.Database.BeginTransactionAsync();
            try
            {
                var producto = await ValidarPropiedadProductoAsync(usuarioId, productoId);
                if (producto == null) return ResultadoOperacion<ImagenProductoDto>.SetError("Producto no encontrado.");

                var cantidadVariantes = await _context.VariantesProducto
                    .CountAsync(v => v.ProductoId == productoId);
                var limiteImagenes = LimiteImagenesPorVariantes(cantidadVariantes);
                var cantidadImagenes = await _context.ImagenesProducto
                    .CountAsync(i => i.ProductoId == productoId);
                if (cantidadImagenes >= limiteImagenes)
                    return ResultadoOperacion<ImagenProductoDto>.SetError(
                        $"Máximo {limiteImagenes} imágenes por producto.");

                if (!IdentificadorMedia.EsValido(dto.Url))
                    return ResultadoOperacion<ImagenProductoDto>.SetError(IdentificadorMedia.MensajeError);

                // Si esta nueva es principal, quitar el flag de las demás
                if (dto.EsPrincipal)
                {
                    var otras = await _context.ImagenesProducto.Where(i => i.ProductoId == productoId).ToListAsync();
                    foreach (var o in otras) o.EsPrincipal = false;
                }

                var imagen = new ImagenProducto
                {
                    ProductoId = productoId,
                    Url = dto.Url,
                    TextoAlt = dto.TextoAlt,
                    Orden = dto.Orden,
                    EsPrincipal = dto.EsPrincipal
                };
                _context.ImagenesProducto.Add(imagen);
                await _context.SaveChangesAsync();
                await trx.CommitAsync();

                return ResultadoOperacion<ImagenProductoDto>.SetExito(imagen.ToDto());
            }
            catch (Exception ex)
            {
                await trx.RollbackAsync();
                _logger.LogError(ex, "Error en ProductoServicio.AgregarImagenAsync");
                return ResultadoOperacion<ImagenProductoDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<ImagenProductoDto>> ActualizarImagenAsync(
            Guid usuarioId, int imagenId, ActualizarImagenDto dto)
        {
            using var trx = await _context.Database.BeginTransactionAsync();
            try
            {
                var imagen = await _context.ImagenesProducto
                    .Include(i => i.Producto)
                    .FirstOrDefaultAsync(i => i.ImagenId == imagenId);
                if (imagen == null) return ResultadoOperacion<ImagenProductoDto>.SetError("Imagen no encontrada.");

                var vendedor = await ObtenerVendedorAsync(usuarioId);
                if (vendedor == null || imagen.Producto.VendedorId != vendedor.VendedorId)
                    return ResultadoOperacion<ImagenProductoDto>.SetError("No tienes permiso.");

                if (dto.EsPrincipal && !imagen.EsPrincipal)
                {
                    var otras = await _context.ImagenesProducto
                        .Where(i => i.ProductoId == imagen.ProductoId && i.ImagenId != imagenId).ToListAsync();
                    foreach (var o in otras) o.EsPrincipal = false;
                }

                imagen.TextoAlt = dto.TextoAlt;
                imagen.Orden = dto.Orden;
                imagen.EsPrincipal = dto.EsPrincipal;

                await _context.SaveChangesAsync();
                await trx.CommitAsync();
                return ResultadoOperacion<ImagenProductoDto>.SetExito(imagen.ToDto());
            }
            catch (Exception ex)
            {
                await trx.RollbackAsync();
                _logger.LogError(ex, "Error en ProductoServicio.ActualizarImagenAsync");
                return ResultadoOperacion<ImagenProductoDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<bool>> EliminarImagenAsync(Guid usuarioId, int imagenId)
        {
            try
            {
                var imagen = await _context.ImagenesProducto
                    .Include(i => i.Producto)
                    .FirstOrDefaultAsync(i => i.ImagenId == imagenId);
                if (imagen == null) return ResultadoOperacion<bool>.SetError("Imagen no encontrada.");

                var vendedor = await ObtenerVendedorAsync(usuarioId);
                if (vendedor == null || imagen.Producto.VendedorId != vendedor.VendedorId)
                    return ResultadoOperacion<bool>.SetError("No tienes permiso.");

                var totalImagenes = await _context.ImagenesProducto
                    .CountAsync(i => i.ProductoId == imagen.ProductoId);
                if (totalImagenes <= MinImagenesProducto)
                    return ResultadoOperacion<bool>.SetError(
                        $"El producto debe tener al menos {MinImagenesProducto} imágenes. Sube otra antes de quitar esta.");

                var eraPrincipal = imagen.EsPrincipal;
                _context.ImagenesProducto.Remove(imagen);
                if (eraPrincipal)
                {
                    // Siempre debe quedar una portada.
                    var siguiente = await _context.ImagenesProducto
                        .Where(i => i.ProductoId == imagen.ProductoId && i.ImagenId != imagen.ImagenId)
                        .OrderBy(i => i.Orden).FirstOrDefaultAsync();
                    if (siguiente != null) siguiente.EsPrincipal = true;
                }
                await _context.SaveChangesAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ProductoServicio.EliminarImagenAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────
        // OFERTAS
        // ─────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<OfertaDto>> CrearOfertaAsync(
            Guid usuarioId, int productoId, CrearOfertaDto dto)
        {
            try
            {
                var producto = await ValidarPropiedadProductoAsync(usuarioId, productoId);
                if (producto == null) return ResultadoOperacion<OfertaDto>.SetError("Producto no encontrado.");

                if (dto.PorcentajeDescuento is not > 0 && dto.PrecioOferta is not > 0)
                    return ResultadoOperacion<OfertaDto>.SetError(
                        "Debes indicar un porcentaje o un precio de oferta mayor a cero.");

                var fechaInicio = FechaHoraUtil.InicioDiaUtc(dto.FechaInicio);
                var fechaFin = FechaHoraUtil.FinDiaUtc(dto.FechaFin);

                if (fechaFin <= fechaInicio)
                    return ResultadoOperacion<OfertaDto>.SetError(
                        "La fecha de fin debe ser mayor que la fecha de inicio.");

                // Precio de referencia para convertir "precio fijo" → porcentaje.
                var productoConVariantes = await _context.Productos
                    .Include(p => p.Variantes)
                    .AsNoTracking()
                    .FirstAsync(p => p.ProductoId == productoId);

                var alcance = NormalizarAlcance(dto.Alcance);
                var varianteIds = (dto.VarianteIds ?? new List<int>()).Where(id => id > 0).Distinct().ToList();
                var errorAlcance = await ValidarAlcanceAsync(
                    productoId, alcance, varianteIds, fechaInicio, fechaFin, ignorarOfertaId: null, estaraActiva: true);
                if (errorAlcance != null)
                    return ResultadoOperacion<OfertaDto>.SetError(errorAlcance);

                var precioReferencia = ObtenerPrecioReferenciaOferta(
                    productoConVariantes, alcance == Oferta.AlcanceVariante ? varianteIds : null);
                if (precioReferencia <= 0)
                    return ResultadoOperacion<OfertaDto>.SetError(
                        "Define un precio válido (en el producto o en al menos una variante) antes de crear una oferta.");

                (decimal porcentaje, decimal precioOferta) descuento;
                try
                {
                    descuento = CalcularDescuento(
                        precioReferencia, dto.PorcentajeDescuento, dto.PrecioOferta);
                }
                catch (ArgumentException ex)
                {
                    return ResultadoOperacion<OfertaDto>.SetError(ex.Message);
                }

                var (porcentaje, precioOferta) = descuento;

                if (porcentaje <= 0)
                    return ResultadoOperacion<OfertaDto>.SetError(
                        "El descuento debe ser mayor a 0%. Si ingresaste un precio fijo, asegúrate de que sea menor al precio de la variante más barata.");

                var oferta = new Oferta
                {
                    ProductoId = productoId,
                    Alcance = alcance,
                    Nombre = dto.Nombre,
                    PorcentajeDescuento = porcentaje,
                    // Guardamos también el precio calculado (referencial); el cálculo real se
                    // hace siempre con el porcentaje sobre cada variante.
                    PrecioOferta = precioOferta,
                    FechaInicio = fechaInicio,
                    FechaFin = fechaFin,
                    Activa = true
                };
                if (alcance == Oferta.AlcanceVariante)
                {
                    foreach (var varianteId in varianteIds)
                        oferta.VariantesEnlazadas.Add(new OfertaVariante { VarianteId = varianteId });
                }

                _context.Ofertas.Add(oferta);
                await _context.SaveChangesAsync();
                _destacadosServicio.InvalidarCacheListadoPublico();

                return ResultadoOperacion<OfertaDto>.SetExito(oferta.ToDto());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ProductoServicio.CrearOfertaAsync");
                return ResultadoOperacion<OfertaDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<OfertaDto>> ActualizarOfertaAsync(
            Guid usuarioId, int ofertaId, ActualizarOfertaDto dto)
        {
            try
            {
                var oferta = await _context.Ofertas
                    .Include(o => o.Producto)
                    .Include(o => o.VariantesEnlazadas)
                    .FirstOrDefaultAsync(o => o.OfertaId == ofertaId);
                if (oferta == null) return ResultadoOperacion<OfertaDto>.SetError("Oferta no encontrada.");

                var vendedor = await ObtenerVendedorAsync(usuarioId);
                if (vendedor == null || oferta.Producto.VendedorId != vendedor.VendedorId)
                    return ResultadoOperacion<OfertaDto>.SetError("No tienes permiso.");

                var fechaInicio = FechaHoraUtil.InicioDiaUtc(dto.FechaInicio);
                var fechaFin = FechaHoraUtil.FinDiaUtc(dto.FechaFin);

                if (fechaFin <= fechaInicio)
                    return ResultadoOperacion<OfertaDto>.SetError(
                        "La fecha de fin debe ser mayor que la fecha de inicio.");

                if (dto.PorcentajeDescuento is not > 0 && dto.PrecioOferta is not > 0)
                    return ResultadoOperacion<OfertaDto>.SetError(
                        "Debes indicar un porcentaje o un precio de oferta mayor a cero.");

                var productoConVariantes = await _context.Productos
                    .Include(p => p.Variantes)
                    .AsNoTracking()
                    .FirstAsync(p => p.ProductoId == oferta.ProductoId);

                var alcance = NormalizarAlcance(dto.Alcance);
                var varianteIds = (dto.VarianteIds ?? new List<int>()).Where(id => id > 0).Distinct().ToList();
                var errorAlcance = await ValidarAlcanceAsync(
                    oferta.ProductoId, alcance, varianteIds, fechaInicio, fechaFin, oferta.OfertaId, oferta.Activa);
                if (errorAlcance != null)
                    return ResultadoOperacion<OfertaDto>.SetError(errorAlcance);

                var precioReferencia = ObtenerPrecioReferenciaOferta(
                    productoConVariantes, alcance == Oferta.AlcanceVariante ? varianteIds : null);
                if (precioReferencia <= 0)
                    return ResultadoOperacion<OfertaDto>.SetError(
                        "El producto no tiene un precio válido.");

                (decimal porcentaje, decimal precioOferta) descuento;
                try
                {
                    descuento = CalcularDescuento(
                        precioReferencia, dto.PorcentajeDescuento, dto.PrecioOferta);
                }
                catch (ArgumentException ex)
                {
                    return ResultadoOperacion<OfertaDto>.SetError(ex.Message);
                }

                var (porcentaje, precioOferta) = descuento;

                if (porcentaje <= 0)
                    return ResultadoOperacion<OfertaDto>.SetError(
                        "El descuento debe ser mayor a 0%. Si ingresaste un precio fijo, asegúrate de que sea menor al precio de la variante más barata.");

                oferta.Nombre = dto.Nombre;
                oferta.Alcance = alcance;
                oferta.PorcentajeDescuento = porcentaje;
                oferta.PrecioOferta = precioOferta;
                oferta.FechaInicio = fechaInicio;
                oferta.FechaFin = fechaFin;
                SincronizarVariantes(oferta, alcance, varianteIds);

                await _context.SaveChangesAsync();
                _destacadosServicio.InvalidarCacheListadoPublico();
                return ResultadoOperacion<OfertaDto>.SetExito(oferta.ToDto());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ProductoServicio.ActualizarOfertaAsync");
                return ResultadoOperacion<OfertaDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<List<OfertaDto>>> ListarOfertasAsync(Guid usuarioId, int productoId)
        {
            try
            {
                var producto = await ValidarPropiedadProductoAsync(usuarioId, productoId);
                if (producto == null)
                    return ResultadoOperacion<List<OfertaDto>>.SetError("Producto no encontrado.");

                var ofertas = await _context.Ofertas.AsNoTracking()
                    .Include(o => o.VariantesEnlazadas)
                    .Where(o => o.ProductoId == productoId)
                    .OrderByDescending(o => o.OfertaId)
                    .ToListAsync();

                return ResultadoOperacion<List<OfertaDto>>.SetExito(
                    ofertas.Select(o => o.ToDto()).ToList());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ProductoServicio.ListarOfertasAsync");
                return ResultadoOperacion<List<OfertaDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<bool>> ActivarOfertaAsync(Guid usuarioId, int ofertaId)
        {
            try
            {
                var oferta = await _context.Ofertas
                    .Include(o => o.Producto)
                    .Include(o => o.VariantesEnlazadas)
                    .FirstOrDefaultAsync(o => o.OfertaId == ofertaId);
                if (oferta == null) return ResultadoOperacion<bool>.SetError("Oferta no encontrada.");

                var vendedor = await ObtenerVendedorAsync(usuarioId);
                if (vendedor == null || oferta.Producto.VendedorId != vendedor.VendedorId)
                    return ResultadoOperacion<bool>.SetError("No tienes permiso.");

                var ids = oferta.VariantesEnlazadas.Select(v => v.VarianteId).ToList();
                var errorAlcance = await ValidarAlcanceAsync(
                    oferta.ProductoId, oferta.Alcance, ids, oferta.FechaInicio, oferta.FechaFin, oferta.OfertaId, estaraActiva: true);
                if (errorAlcance != null)
                    return ResultadoOperacion<bool>.SetError(errorAlcance);

                oferta.Activa = true;
                await _context.SaveChangesAsync();
                _destacadosServicio.InvalidarCacheListadoPublico();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ProductoServicio.ActivarOfertaAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<bool>> DesactivarOfertaAsync(Guid usuarioId, int ofertaId)
        {
            try
            {
                var oferta = await _context.Ofertas
                    .Include(o => o.Producto)
                    .FirstOrDefaultAsync(o => o.OfertaId == ofertaId);
                if (oferta == null) return ResultadoOperacion<bool>.SetError("Oferta no encontrada.");

                var vendedor = await ObtenerVendedorAsync(usuarioId);
                if (vendedor == null || oferta.Producto.VendedorId != vendedor.VendedorId)
                    return ResultadoOperacion<bool>.SetError("No tienes permiso.");

                oferta.Activa = false;
                await _context.SaveChangesAsync();
                _destacadosServicio.InvalidarCacheListadoPublico();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ProductoServicio.DesactivarOfertaAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<bool>> EliminarOfertaAsync(Guid usuarioId, int ofertaId)
        {
            try
            {
                var oferta = await _context.Ofertas
                    .Include(o => o.Producto)
                    .FirstOrDefaultAsync(o => o.OfertaId == ofertaId);
                if (oferta == null) return ResultadoOperacion<bool>.SetError("Oferta no encontrada.");

                var vendedor = await ObtenerVendedorAsync(usuarioId);
                if (vendedor == null || oferta.Producto.VendedorId != vendedor.VendedorId)
                    return ResultadoOperacion<bool>.SetError("No tienes permiso.");

                _context.Ofertas.Remove(oferta);
                await _context.SaveChangesAsync();
                _destacadosServicio.InvalidarCacheListadoPublico();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ProductoServicio.EliminarOfertaAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────
        // HELPERS PRIVADOS
        // ─────────────────────────────────────────────────────
        private async Task<Vendedor?> ObtenerVendedorAsync(Guid usuarioId)
        {
            return await _context.Vendedores.FirstOrDefaultAsync(v => v.UsuarioId == usuarioId);
        }

        private async Task<Producto?> CargarProductoCompletoAsync(int productoId)
        {
            return await _context.Productos
                .Include(p => p.Categoria)
                .Include(p => p.Variantes).ThenInclude(v => v.Stock)
                .Include(p => p.Variantes).ThenInclude(v => v.AtributosValor)
                .Include(p => p.Imagenes)
                .Include(p => p.Ofertas).ThenInclude(o => o.VariantesEnlazadas)
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.ProductoId == productoId);
        }

        private async Task SincronizarAtributosVarianteAsync(int varianteId, int categoriaId, List<int>? ids)
        {
            var actuales = await _context.VarianteAtributosValor
                .Where(x => x.VarianteId == varianteId)
                .ToListAsync();
            _context.VarianteAtributosValor.RemoveRange(actuales);
            if (ids == null || ids.Count == 0) return;

            var permitidos = await _context.AtributosValor
                .Where(v => ids.Contains(v.AtributoValorId) && v.Activo && v.Atributo.Activo && v.Atributo.Nivel == Atributo.NivelVariante)
                .Where(v => _context.CategoriaAtributos.Any(ca => ca.CategoriaId == categoriaId && ca.AtributoId == v.AtributoId))
                .Select(v => v.AtributoValorId)
                .Distinct()
                .ToListAsync();

            foreach (var valorId in permitidos)
            {
                _context.VarianteAtributosValor.Add(new VarianteAtributoValor
                {
                    VarianteId = varianteId,
                    AtributoValorId = valorId
                });
            }
        }

        /// <summary>Mínimo de imágenes para crear o publicar un producto.</summary>
        public const int MinImagenesProducto = 2;
        /// <summary>Máximo de imágenes por producto.</summary>
        public const int MaxImagenesProducto = 6;

        // Se mantiene la firma por compatibilidad: el máximo ya no depende de las variantes.
        private static int LimiteImagenesPorVariantes(int cantidadVariantes) => MaxImagenesProducto;

        private async Task<(bool Ok, string Nombre, int? OpcionVarianteId, string? Error)> ResolverDatosVarianteAsync(
            int? opcionVarianteId, string? nombreLibre)
        {
            if (opcionVarianteId is int id)
            {
                var opcion = await _context.OpcionesVariante.AsNoTracking()
                    .FirstOrDefaultAsync(o => o.OpcionVarianteId == id && o.Activo);
                if (opcion == null)
                    return (false, "", null, "La opción de variante no existe o está inactiva.");
                return (true, opcion.Nombre, opcion.OpcionVarianteId, null);
            }

            var nombre = (nombreLibre ?? "").Trim();
            if (string.IsNullOrWhiteSpace(nombre))
                return (false, "", null, "Elige una opción de variante.");
            return (true, nombre, null, null);
        }

        private async Task<Producto?> ValidarPropiedadProductoAsync(Guid usuarioId, int productoId)
        {
            var vendedor = await ObtenerVendedorAsync(usuarioId);
            if (vendedor == null) return null;
            var producto = await _context.Productos.FirstOrDefaultAsync(p => p.ProductoId == productoId);
            if (producto == null || producto.VendedorId != vendedor.VendedorId) return null;
            return producto;
        }

        /// <summary>
        /// Convierte lo ingresado por el vendedor a la dupla (porcentaje, precio referencial).
        /// El porcentaje es la fuente de verdad; el precio se guarda como referencia.
        /// </summary>
        private static (decimal porcentaje, decimal precioOferta) CalcularDescuento(
            decimal precioReferencia, decimal? porcentaje, decimal? precioOferta)
        {
            if (porcentaje is > 0 and <= 99)
            {
                var pct = Math.Round(porcentaje.Value, 2);
                var precio = Math.Round(precioReferencia * (1 - pct / 100m), 2, MidpointRounding.AwayFromZero);
                return (pct, Math.Max(0.01m, precio));
            }

            if (precioOferta is > 0 && precioReferencia > 0 && precioOferta.Value < precioReferencia)
            {
                var pct = Math.Round((1 - precioOferta.Value / precioReferencia) * 100m, 2, MidpointRounding.AwayFromZero);
                pct = Math.Clamp(pct, 0.01m, 99m);
                return (pct, precioOferta.Value);
            }

            throw new ArgumentException(
                "Ingresa un porcentaje entre 1 y 99, o un precio fijo menor al precio del producto.");
        }

        /// <summary>
        /// El precio de venta vive en la variante. precio_base solo guarda el menor,
        /// para listados que todavía leen esa columna.
        /// </summary>
        private async Task SincronizarPrecioDesdeVariantesAsync(int productoId)
        {
            var menor = await _context.VariantesProducto
                .Where(v => v.ProductoId == productoId && v.Activa && v.Precio > 0)
                .Select(v => (decimal?)v.Precio)
                .MinAsync();
            var producto = await _context.Productos.FirstAsync(p => p.ProductoId == productoId);
            producto.PrecioBase = menor;
            await _context.SaveChangesAsync();
        }

        private static string NormalizarAlcance(string? alcance) =>
            string.Equals(alcance, Oferta.AlcanceVariante, StringComparison.OrdinalIgnoreCase)
                ? Oferta.AlcanceVariante
                : Oferta.AlcanceProducto;

        /// <summary>
        /// Una oferta general no se solapa con otra general. Una oferta de variante
        /// no se solapa con otra de variante que comparta alguna variante.
        /// La específica convive con la general: al cobrar, gana la de la variante.
        /// </summary>
        private async Task<string?> ValidarAlcanceAsync(
            int productoId,
            string alcance,
            IReadOnlyCollection<int> varianteIds,
            DateTime inicio,
            DateTime fin,
            int? ignorarOfertaId,
            bool estaraActiva)
        {
            if (!estaraActiva) return null;

            if (alcance == Oferta.AlcanceVariante)
            {
                if (varianteIds.Count == 0)
                    return "Elige al menos una variante para esta oferta.";

                var validas = await _context.VariantesProducto.AsNoTracking()
                    .CountAsync(v => v.ProductoId == productoId && v.Activa && varianteIds.Contains(v.VarianteId));
                if (validas != varianteIds.Count)
                    return "Alguna variante no pertenece a este producto o está inactiva.";
            }

            var otras = await _context.Ofertas.AsNoTracking()
                .Include(o => o.VariantesEnlazadas)
                .Where(o => o.ProductoId == productoId
                            && o.Activa
                            && (ignorarOfertaId == null || o.OfertaId != ignorarOfertaId)
                            && o.FechaInicio < fin
                            && o.FechaFin > inicio)
                .ToListAsync();

            if (alcance == Oferta.AlcanceProducto)
            {
                return otras.Any(o => !PrecioOfertaUtil.EsDeVariante(o))
                    ? "Este producto ya tiene una oferta general activa en esas fechas."
                    : null;
            }

            return otras.Any(o =>
                    PrecioOfertaUtil.EsDeVariante(o)
                    && o.VariantesEnlazadas.Any(v => varianteIds.Contains(v.VarianteId)))
                ? "Alguna variante elegida ya tiene otra oferta específica activa en esas fechas."
                : null;
        }

        private void SincronizarVariantes(Oferta oferta, string alcance, IReadOnlyCollection<int> varianteIds)
        {
            if (oferta.VariantesEnlazadas.Count > 0)
            {
                _context.OfertasVariante.RemoveRange(oferta.VariantesEnlazadas);
                oferta.VariantesEnlazadas.Clear();
            }

            if (alcance != Oferta.AlcanceVariante) return;

            foreach (var varianteId in varianteIds)
                oferta.VariantesEnlazadas.Add(new OfertaVariante { OfertaId = oferta.OfertaId, VarianteId = varianteId });
        }

        /// <summary>
        /// Precio que se usa como base para convertir la oferta a porcentaje.
        /// Si el producto tiene variantes activas, usa la más barata (así el porcentaje
        /// resultante nunca deja precios negativos en ninguna variante).
        /// Con alcance de variante, la referencia es la más barata de las elegidas.
        /// </summary>
        private static decimal ObtenerPrecioReferenciaOferta(
            Producto producto, IReadOnlyCollection<int>? soloVariantes = null)
        {
            var variantes = producto.Variantes?.Where(v => v.Activa) ?? Enumerable.Empty<VarianteProducto>();
            if (soloVariantes is { Count: > 0 })
                variantes = variantes.Where(v => soloVariantes.Contains(v.VarianteId));
            if (variantes.Any())
                return variantes.Min(v => v.Precio);
            return producto.PrecioBase ?? 0;
        }

        private static string GenerarSlugProducto(string nombre, string slugTienda)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var c in nombre.Trim().ToLowerInvariant())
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
            var slugBase = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), "-+", "-").Trim('-');
            return $"{slugTienda}-{slugBase}";
        }
    }
}
