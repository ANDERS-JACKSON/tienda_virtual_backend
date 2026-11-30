using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Modelo.VentaXqm;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.ReporteXqm;
using TiendaVirtual.Intercambio.Dto.Sistema;

namespace TiendaVirtual.Dominio.Servicios.ReporteXqm.Implementacion
{
    public partial class ReporteAdminServicio
    {
        public async Task<ResultadoOperacion<ReporteVentasPeriodoDto>> VentasAsync(int anio, int mes)
        {
            try
            {
                var p = ResolverPeriodoTabla(anio, mes);
                var resumen = await ResumenVentasAsync(p.Desde, p.HastaExclusivo);
                var anterior = await ResumenVentasAsync(p.DesdeAnterior, p.HastaAnteriorExclusivo);
                var serie = p.Mes > 0
                    ? await SerieDiariaVentasAsync(p)
                    : await SerieMensualVentasAsync(p);
                var porEstado = await _context.Ordenes.AsNoTracking()
                    .Where(o => o.Fecha >= p.Desde && o.Fecha < p.HastaExclusivo)
                    .GroupBy(o => o.Estado)
                    .Select(g => new { Estado = g.Key, Cantidad = g.Count(), Monto = g.Sum(o => o.Total) })
                    .ToListAsync();

                var totalPedidos = porEstado.Sum(x => x.Cantidad);
                var cancelados = porEstado.Where(x => x.Estado == TipoEstadoOrden.Cancelada).Sum(x => x.Cantidad);
                var tasaCancel = totalPedidos > 0 ? cancelados * 100m / totalPedidos : 0;

                return ResultadoOperacion<ReporteVentasPeriodoDto>.SetExito(new ReporteVentasPeriodoDto
                {
                    Periodo = p.ToDto(),
                    Kpis = new List<ReporteKpiDto>
                    {
                        Kpi("ventas", "Ventas", resumen.Ventas, "moneda", anterior.Ventas),
                        Kpi("pedidos", "Pedidos", resumen.Pedidos, "entero", anterior.Pedidos),
                        Kpi("ticket", "Ticket promedio", resumen.Ticket, "moneda", anterior.Ticket),
                        Kpi("unidades", "Unidades", resumen.Unidades, "entero", anterior.Unidades),
                        Kpi("envio", "Envío cobrado", resumen.Envio, "moneda", anterior.Envio),
                        Kpi("descuentos", "Descuentos", resumen.Descuentos, "moneda", anterior.Descuentos),
                        Kpi("clientes", "Clientes", resumen.Clientes, "entero", anterior.Clientes),
                        Kpi("cancelacion", "Tasa de cancelación", Math.Round(tasaCancel, 1), "porcentaje", null)
                    },
                    Serie = serie,
                    PorEstado = porEstado.Select(d => new ReporteEstadoDto
                    {
                        Estado = new EnumeracionDto((int)d.Estado, d.Estado.GetDescription()),
                        Cantidad = d.Cantidad,
                        MontoTotal = d.Monto
                    }).ToList()
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ReporteAdminServicio.VentasAsync");
                return ResultadoOperacion<ReporteVentasPeriodoDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<ReporteClientesPeriodoDto>> ClientesAsync(int anio, int mes)
        {
            try
            {
                var p = ResolverPeriodoTabla(anio, mes);
                var agregados = await Ventas(p.Desde, p.HastaExclusivo)
                    .GroupBy(o => o.ClienteId)
                    .Select(g => new
                    {
                        ClienteId = g.Key,
                        Correo = g.Max(o => o.CorreoCliente)!,
                        Telefono = g.Max(o => o.TelefonoCliente),
                        Pedidos = g.Count(),
                        Total = g.Sum(o => o.Total),
                        UltimaCompra = g.Max(o => o.Fecha)
                    })
                    .OrderByDescending(c => c.Total)
                    .ThenByDescending(c => c.Pedidos)
                    .ToListAsync();

                var ids = agregados.Select(c => c.ClienteId).ToList();
                var nombres = ids.Count == 0
                    ? new Dictionary<Guid, string>()
                    : await _context.Usuarios.AsNoTracking()
                        .Where(u => ids.Contains(u.UsuarioId))
                        .Select(u => new
                        {
                            u.UsuarioId,
                            Nombre = (u.Persona.Nombres + " " + u.Persona.ApellidoPaterno).Trim()
                        })
                        .ToDictionaryAsync(u => u.UsuarioId, u => u.Nombre);

                var primeras = ids.Count == 0
                    ? new Dictionary<Guid, DateTime>()
                    : await _context.Ordenes.AsNoTracking()
                        .Where(o => ids.Contains(o.ClienteId) && EstadosOrdenPagada.Contains(o.Estado))
                        .GroupBy(o => o.ClienteId)
                        .Select(g => new { ClienteId = g.Key, Primera = g.Min(o => o.Fecha) })
                        .ToDictionaryAsync(x => x.ClienteId, x => x.Primera);

                var filas = agregados.Select(c =>
                {
                    var nuevo = primeras.TryGetValue(c.ClienteId, out var primera) && primera >= p.Desde;
                    return new ReporteClienteFilaDto
                    {
                        ClienteId = c.ClienteId,
                        Nombre = nombres.GetValueOrDefault(c.ClienteId) ?? c.Correo,
                        Correo = c.Correo,
                        Telefono = c.Telefono,
                        Pedidos = c.Pedidos,
                        Total = c.Total,
                        Ticket = c.Pedidos > 0 ? Math.Round(c.Total / c.Pedidos, 2) : 0,
                        UltimaCompra = c.UltimaCompra,
                        Nuevo = nuevo
                    };
                }).ToList();

                var resumen = await ResumenVentasAsync(p.Desde, p.HastaExclusivo);
                var anterior = await ResumenVentasAsync(p.DesdeAnterior, p.HastaAnteriorExclusivo);
                return ResultadoOperacion<ReporteClientesPeriodoDto>.SetExito(new ReporteClientesPeriodoDto
                {
                    Periodo = p.ToDto(),
                    Kpis = new List<ReporteKpiDto>
                    {
                        Kpi("clientes", "Clientes", resumen.Clientes, "entero", anterior.Clientes),
                        Kpi("nuevos", "Nuevos", filas.Count(f => f.Nuevo), "entero", null),
                        Kpi("ventas", "Ventas", resumen.Ventas, "moneda", anterior.Ventas)
                    },
                    Filas = filas
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ReporteAdminServicio.ClientesAsync");
                return ResultadoOperacion<ReporteClientesPeriodoDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<ReporteProductosPeriodoDto>> ProductosAsync(int anio, int mes)
        {
            try
            {
                var p = ResolverPeriodoTabla(anio, mes);
                var filas = await Lineas(p.Desde, p.HastaExclusivo)
                    .GroupBy(i => new
                    {
                        ProductoId = i.Variante != null ? i.Variante.ProductoId : (int?)null,
                        Nombre = i.NombreProducto
                    })
                    .Select(g => new ReporteProductoFilaDto
                    {
                        ProductoId = g.Key.ProductoId,
                        Nombre = g.Max(i => i.Variante != null ? i.Variante.Producto.Nombre : i.NombreProducto)!,
                        Tienda = g.Max(i => i.Suborden.Vendedor.NombreTienda),
                        Unidades = g.Sum(i => i.Cantidad),
                        Pedidos = g.Select(i => i.Suborden.OrdenId).Distinct().Count(),
                        Ingresos = g.Sum(i => i.TotalLinea)
                    })
                    .OrderByDescending(f => f.Unidades)
                    .ThenByDescending(f => f.Ingresos)
                    .ToListAsync();

                var resumen = await ResumenVentasAsync(p.Desde, p.HastaExclusivo);
                return ResultadoOperacion<ReporteProductosPeriodoDto>.SetExito(new ReporteProductosPeriodoDto
                {
                    Periodo = p.ToDto(),
                    Kpis = new List<ReporteKpiDto>
                    {
                        Kpi("unidades", "Unidades", resumen.Unidades, "entero", null),
                        Kpi("productos", "Productos", filas.Count, "entero", null),
                        Kpi("ingresos", "Ingresos", filas.Sum(f => f.Ingresos), "moneda", null)
                    },
                    Filas = filas
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ReporteAdminServicio.ProductosAsync");
                return ResultadoOperacion<ReporteProductosPeriodoDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<ReporteCategoriasTiendasDto>> CategoriasTiendasAsync(int anio, int mes)
        {
            try
            {
                var p = ResolverPeriodoTabla(anio, mes);
                var categorias = await Lineas(p.Desde, p.HastaExclusivo)
                    .Where(i => i.VarianteId != null && i.Variante!.Producto != null)
                    .GroupBy(i => i.Variante!.Producto!.Categoria.Nombre)
                    .Select(g => new ReporteAgrupadoFilaDto
                    {
                        Nombre = g.Key,
                        Unidades = g.Sum(i => i.Cantidad),
                        Pedidos = g.Select(i => i.Suborden.OrdenId).Distinct().Count(),
                        Ingresos = g.Sum(i => i.TotalLinea)
                    })
                    .OrderByDescending(f => f.Ingresos)
                    .ToListAsync();

                var tiendas = await Lineas(p.Desde, p.HastaExclusivo)
                    .GroupBy(i => i.Suborden.Vendedor.NombreTienda)
                    .Select(g => new ReporteAgrupadoFilaDto
                    {
                        Nombre = g.Key,
                        Unidades = g.Sum(i => i.Cantidad),
                        Pedidos = g.Select(i => i.Suborden.OrdenId).Distinct().Count(),
                        Ingresos = g.Sum(i => i.TotalLinea)
                    })
                    .OrderByDescending(f => f.Ingresos)
                    .ToListAsync();

                return ResultadoOperacion<ReporteCategoriasTiendasDto>.SetExito(new ReporteCategoriasTiendasDto
                {
                    Periodo = p.ToDto(),
                    Kpis = new List<ReporteKpiDto>
                    {
                        Kpi("categorias", "Categorías", categorias.Count, "entero", null),
                        Kpi("tiendas", "Tiendas", tiendas.Count, "entero", null),
                        Kpi("ingresos", "Ingresos", tiendas.Sum(t => t.Ingresos), "moneda", null)
                    },
                    Categorias = categorias,
                    Tiendas = tiendas
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ReporteAdminServicio.CategoriasTiendasAsync");
                return ResultadoOperacion<ReporteCategoriasTiendasDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<ReporteEnviosPeriodoDto>> EnviosAsync(int anio, int mes)
        {
            try
            {
                var p = ResolverPeriodoTabla(anio, mes);
                var metodos = await Ventas(p.Desde, p.HastaExclusivo)
                    .SelectMany(o => o.Subordenes)
                    .GroupBy(s => s.Orden.ModalidadEntrega == "recojo"
                        ? ("Recojo · " + (s.Orden.PuntoRecojoNombre ?? "tienda"))
                        : (s.MetodoEnvio != null ? s.MetodoEnvio.Nombre : "Sin método"))
                    .Select(g => new ReporteEnvioFilaDto
                    {
                        Nombre = g.Key,
                        Pedidos = g.Select(s => s.OrdenId).Distinct().Count(),
                        CobradoEnvio = g.Sum(s => s.MontoEnvio),
                        Ventas = g.Sum(s => s.Subtotal + s.MontoEnvio)
                    })
                    .OrderByDescending(f => f.Pedidos)
                    .ToListAsync();

                var destinos = await Ventas(p.Desde, p.HastaExclusivo)
                    .GroupBy(o => o.ModalidadEntrega == "recojo"
                        ? (o.PuntoRecojoNombre ?? "Recojo en tienda")
                        : "Envío a domicilio")
                    .Select(g => new ReporteEnvioFilaDto
                    {
                        Nombre = g.Key,
                        Pedidos = g.Count(),
                        CobradoEnvio = g.Sum(o => o.TotalEnvio),
                        Ventas = g.Sum(o => o.Total)
                    })
                    .OrderByDescending(f => f.Pedidos)
                    .ToListAsync();

                var resumen = await ResumenVentasAsync(p.Desde, p.HastaExclusivo);
                return ResultadoOperacion<ReporteEnviosPeriodoDto>.SetExito(new ReporteEnviosPeriodoDto
                {
                    Periodo = p.ToDto(),
                    Kpis = new List<ReporteKpiDto>
                    {
                        Kpi("pedidos", "Pedidos", resumen.Pedidos, "entero", null),
                        Kpi("envio", "Envío cobrado", resumen.Envio, "moneda", null)
                    },
                    Metodos = metodos,
                    Destinos = destinos
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ReporteAdminServicio.EnviosAsync");
                return ResultadoOperacion<ReporteEnviosPeriodoDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<ReporteCuponesPeriodoDto>> CuponesAsync(int anio, int mes)
        {
            try
            {
                var p = ResolverPeriodoTabla(anio, mes);
                var filas = await Ventas(p.Desde, p.HastaExclusivo)
                    .Where(o => o.CuponPedidoId != null)
                    .GroupBy(o => o.CuponPedidoId)
                    .Select(g => new ReporteCuponFilaDto
                    {
                        Codigo = g.Max(o => o.CodigoCupon) ?? g.Max(o => o.CuponPedido!.Codigo) ?? "",
                        Tipo = g.Max(o => o.CuponPedido != null ? o.CuponPedido.TipoDescuento.ToString() : null),
                        Valor = g.Max(o => o.CuponPedido != null ? (decimal?)o.CuponPedido.ValorDescuento : null),
                        Activo = g.Max(o => o.CuponPedido != null ? (bool?)o.CuponPedido.Activo : null),
                        Vence = g.Max(o => o.CuponPedido != null ? o.CuponPedido.ValidoHasta : null),
                        Usos = g.Count(),
                        Descuento = g.Sum(o => o.DescuentoCupon),
                        Ventas = g.Sum(o => o.Total)
                    })
                    .OrderByDescending(f => f.Usos)
                    .ToListAsync();

                return ResultadoOperacion<ReporteCuponesPeriodoDto>.SetExito(new ReporteCuponesPeriodoDto
                {
                    Periodo = p.ToDto(),
                    Kpis = new List<ReporteKpiDto>
                    {
                        Kpi("cupones", "Cupones usados", filas.Count, "entero", null),
                        Kpi("usos", "Usos", filas.Sum(f => f.Usos), "entero", null),
                        Kpi("descuento", "Descuento", filas.Sum(f => f.Descuento), "moneda", null)
                    },
                    Filas = filas
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ReporteAdminServicio.CuponesAsync");
                return ResultadoOperacion<ReporteCuponesPeriodoDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<ReporteInventarioPeriodoDto>> InventarioAsync(
            int anio, int mes, int pagina = 1, int tamanioPagina = 20, string? busqueda = null)
        {
            try
            {
                pagina = Math.Max(1, pagina);
                tamanioPagina = Math.Clamp(tamanioPagina, 1, 50);
                var p = ResolverPeriodoTabla(anio, mes);

                var baseQuery = _context.Stocks.AsNoTracking()
                    .Where(s => s.Variante.Activa && s.Variante.Producto.Estado == TipoEstadoProducto.Activo);

                var kpisAgg = await baseQuery
                    .Select(s => new
                    {
                        Stock = s.CantidadDisponible - s.CantidadReservada,
                        s.UmbralStockBajo
                    })
                    .GroupBy(_ => 1)
                    .Select(g => new
                    {
                        Total = g.Count(),
                        Bajo = g.Count(x => x.Stock <= x.UmbralStockBajo),
                        Sin = g.Count(x => x.Stock <= 0)
                    })
                    .FirstOrDefaultAsync();

                if (!string.IsNullOrWhiteSpace(busqueda))
                {
                    var q = busqueda.Trim().ToLower();
                    baseQuery = baseQuery.Where(s =>
                        s.Variante.Producto.Nombre.ToLower().Contains(q)
                        || (s.Variante.Nombre != null && s.Variante.Nombre.ToLower().Contains(q))
                        || (s.Variante.Sku != null && s.Variante.Sku.ToLower().Contains(q))
                        || s.Variante.Producto.Vendedor.NombreTienda.ToLower().Contains(q));
                }

                var proyectado = baseQuery.Select(s => new
                {
                    s.VarianteId,
                    Producto = s.Variante.Producto.Nombre,
                    Variante = s.Variante.Nombre ?? s.Variante.Sku,
                    s.Variante.Sku,
                    Tienda = s.Variante.Producto.Vendedor.NombreTienda,
                    s.CantidadDisponible,
                    s.CantidadReservada,
                    s.UmbralStockBajo,
                    Stock = s.CantidadDisponible - s.CantidadReservada
                });

                var totalFilas = await proyectado.CountAsync();
                var filasRaw = await proyectado
                    .OrderBy(s => s.Stock)
                    .ThenBy(s => s.Producto)
                    .Skip((pagina - 1) * tamanioPagina)
                    .Take(tamanioPagina)
                    .ToListAsync();

                var ids = filasRaw.Select(s => s.VarianteId).ToList();
                var vendidas = new Dictionary<int, int>();
                if (ids.Count > 0)
                {
                    vendidas = await Lineas(p.Desde, p.HastaExclusivo)
                        .Where(i => i.VarianteId != null && ids.Contains(i.VarianteId.Value))
                        .GroupBy(i => i.VarianteId)
                        .Select(g => new { VarianteId = g.Key!.Value, Unidades = g.Sum(i => i.Cantidad) })
                        .ToDictionaryAsync(x => x.VarianteId, x => x.Unidades);
                }

                var inventario = filasRaw.Select(s =>
                {
                    vendidas.TryGetValue(s.VarianteId, out var unid);
                    return new ReporteInventarioFilaDto
                    {
                        VarianteId = s.VarianteId,
                        Producto = s.Producto,
                        Variante = s.Variante ?? "Única",
                        Sku = s.Sku,
                        Tienda = s.Tienda,
                        Stock = s.Stock,
                        Reservado = s.CantidadReservada,
                        Umbral = s.UmbralStockBajo,
                        StockBajo = s.Stock <= s.UmbralStockBajo,
                        VendidasPeriodo = unid
                    };
                }).ToList();

                return ResultadoOperacion<ReporteInventarioPeriodoDto>.SetExito(new ReporteInventarioPeriodoDto
                {
                    Periodo = p.ToDto(),
                    Kpis = new List<ReporteKpiDto>
                    {
                        Kpi("variantes", "Variantes", kpisAgg?.Total ?? 0, "entero", null),
                        Kpi("bajo", "Stock bajo", kpisAgg?.Bajo ?? 0, "entero", null),
                        Kpi("sin_stock", "Sin stock", kpisAgg?.Sin ?? 0, "entero", null)
                    },
                    Filas = inventario,
                    Pagina = pagina,
                    TamanioPagina = tamanioPagina,
                    TotalRegistros = totalFilas,
                    HayMas = pagina * tamanioPagina < totalFilas
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en ReporteAdminServicio.InventarioAsync");
                return ResultadoOperacion<ReporteInventarioPeriodoDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        private IQueryable<Orden> Ventas(DateTime desde, DateTime hastaExclusivo) =>
            _context.Ordenes.AsNoTracking()
                .Where(o => EstadosOrdenPagada.Contains(o.Estado) && o.Fecha >= desde && o.Fecha < hastaExclusivo);

        private IQueryable<ItemOrden> Lineas(DateTime desde, DateTime hastaExclusivo) =>
            _context.ItemsOrden.AsNoTracking()
                .Where(i => EstadosOrdenPagada.Contains(i.Suborden.Orden.Estado)
                    && i.Suborden.Orden.Fecha >= desde && i.Suborden.Orden.Fecha < hastaExclusivo);

        private async Task<ResumenTabla> ResumenVentasAsync(DateTime desde, DateTime hastaExclusivo)
        {
            var fila = await Ventas(desde, hastaExclusivo)
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    Pedidos = g.Count(),
                    Ventas = g.Sum(o => o.Total),
                    Envio = g.Sum(o => o.TotalEnvio),
                    Descuentos = g.Sum(o => o.TotalDescuento),
                    Clientes = g.Select(o => o.ClienteId).Distinct().Count()
                })
                .FirstOrDefaultAsync();

            var unidades = await Lineas(desde, hastaExclusivo).SumAsync(i => (int?)i.Cantidad) ?? 0;
            var pedidos = fila?.Pedidos ?? 0;
            var ventas = fila?.Ventas ?? 0;
            return new ResumenTabla(
                ventas,
                pedidos,
                pedidos > 0 ? Math.Round(ventas / pedidos, 2) : 0,
                unidades,
                fila?.Envio ?? 0,
                fila?.Descuentos ?? 0,
                fila?.Clientes ?? 0);
        }

        private async Task<List<ReporteSerieTemporalDto>> SerieMensualVentasAsync(PeriodoTabla p)
        {
            var datos = await Ventas(p.Desde, p.HastaExclusivo)
                .GroupBy(o => o.Fecha.Month)
                .Select(g => new { Mes = g.Key, Monto = g.Sum(o => o.Total), Cantidad = g.Count() })
                .ToListAsync();
            return GenerarSerieMensualAnio(p.Anio, datos.ToDictionary(d => d.Mes, d => (d.Monto, d.Cantidad)));
        }

        private async Task<List<ReporteSerieTemporalDto>> SerieDiariaVentasAsync(PeriodoTabla p)
        {
            var datos = await Ventas(p.Desde, p.HastaExclusivo)
                .GroupBy(o => o.Fecha.Date)
                .Select(g => new { Fecha = g.Key, Monto = g.Sum(o => o.Total), Cantidad = g.Count() })
                .ToListAsync();
            var dias = Math.Max(1, (int)(p.HastaExclusivo - p.Desde).TotalDays);
            return GenerarSerieDiaria(p.Desde, dias, datos.ToDictionary(d => d.Fecha, d => (d.Monto, d.Cantidad)));
        }

        private static PeriodoTabla ResolverPeriodoTabla(int anio, int mes)
        {
            var anioUtc = DateTime.UtcNow.Year;
            var anioEfectivo = Math.Clamp(anio <= 0 ? anioUtc : anio, 2020, anioUtc);
            var cultura = new System.Globalization.CultureInfo("es-PE");

            if (mes <= 0)
            {
                var desde = new DateTime(anioEfectivo, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                var hasta = desde.AddYears(1);
                return new PeriodoTabla(anioEfectivo, 0, $"Año {anioEfectivo}", desde, hasta, desde.AddYears(-1), desde);
            }

            var ultimoMes = anioEfectivo == anioUtc ? DateTime.UtcNow.Month : 12;
            mes = Math.Clamp(mes, 1, ultimoMes);
            var inicio = new DateTime(anioEfectivo, mes, 1, 0, 0, 0, DateTimeKind.Utc);
            var etiqueta = cultura.TextInfo.ToTitleCase(inicio.ToString("MMMM yyyy", cultura));
            return new PeriodoTabla(anioEfectivo, mes, etiqueta, inicio, inicio.AddMonths(1), inicio.AddMonths(-1), inicio);
        }

        private static ReporteKpiDto Kpi(string clave, string etiqueta, decimal valor, string formato, decimal? anterior) =>
            new()
            {
                Clave = clave,
                Etiqueta = etiqueta,
                Valor = valor,
                Formato = formato,
                Variacion = anterior is null or 0 ? null : Math.Round((valor - anterior.Value) * 100 / anterior.Value, 1)
            };

        private sealed record PeriodoTabla(
            int Anio, int Mes, string Etiqueta, DateTime Desde, DateTime HastaExclusivo,
            DateTime DesdeAnterior, DateTime HastaAnteriorExclusivo)
        {
            public ReportePeriodoDto ToDto() => new()
            {
                Anio = Anio,
                Mes = Mes,
                Etiqueta = Etiqueta,
                Desde = Desde,
                HastaExclusivo = HastaExclusivo
            };
        }

        private sealed record ResumenTabla(
            decimal Ventas, int Pedidos, decimal Ticket, int Unidades,
            decimal Envio, decimal Descuentos, int Clientes);
    }
}
