using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio;
using TiendaVirtual.Dominio.Opciones;
using TiendaVirtual.Dominio.Servicios.PagoXqm;
using TiendaVirtual.Dominio.Servicios.PagoXqm.Modelos;
using TiendaVirtual.Dominio.Servicios.VentaXqm.Implementacion;
using TiendaVirtual.Pruebas.Fakes;
using Xunit;

namespace TiendaVirtual.Pruebas.Ventas
{
    /// <summary>
    /// Pago aprobado que llega cuando la transacción/pedido ya no lo espera.
    /// Usa PostgreSQL real (transacciones serializables): solo corre si la variable
    /// TV_PG_PRUEBAS tiene una cadena de conexión a una COPIA de la base
    /// (p. ej. CREATE DATABASE tv_pruebas TEMPLATE tienda_virtual_db). Sin ella, no hace nada.
    /// </summary>
    public class PagoTardioTests
    {
        private static readonly string? Conexion = Environment.GetEnvironmentVariable("TV_PG_PRUEBAS");

        [Fact]
        public async Task PagoAprobado_SobrePedidoCancelado_SeReembolsa()
        {
            if (string.IsNullOrWhiteSpace(Conexion)) return;
            var (ctx, servicio, proveedor) = Crear();
            var (ordenId, txId) = await SembrarAsync(ctx, TipoEstadoOrden.Cancelada, TipoEstadoTransaccion.Cancelada);

            var r = await servicio.AplicarResultadoProveedorAsync(Aprobado(txId));

            Assert.True(r.Exito);
            Assert.Equal(1, proveedor.Reembolsos);
            var tx = await ctx.Transacciones.AsNoTracking().FirstAsync(t => t.TransaccionId == txId);
            Assert.Equal(TipoEstadoTransaccion.Reembolsada, tx.Estado);
            var orden = await ctx.Ordenes.AsNoTracking().FirstAsync(o => o.OrdenId == ordenId);
            Assert.Equal(TipoEstadoOrden.Cancelada, orden.Estado);

            // Un segundo aviso del mismo pago no reembolsa dos veces.
            await servicio.AplicarResultadoProveedorAsync(Aprobado(txId));
            Assert.Equal(1, proveedor.Reembolsos);
            await LimpiarAsync(ctx, ordenId);
        }

        [Fact]
        public async Task PagoAprobado_SegundoCobroSobrePedidoYaPagado_SeReembolsa()
        {
            if (string.IsNullOrWhiteSpace(Conexion)) return;
            var (ctx, servicio, proveedor) = Crear();
            var (ordenId, txId) = await SembrarAsync(ctx, TipoEstadoOrden.Pagada, TipoEstadoTransaccion.Pendiente);

            var r = await servicio.AplicarResultadoProveedorAsync(Aprobado(txId));

            Assert.True(r.Exito);
            Assert.Equal(1, proveedor.Reembolsos);
            var tx = await ctx.Transacciones.AsNoTracking().FirstAsync(t => t.TransaccionId == txId);
            Assert.Equal(TipoEstadoTransaccion.Reembolsada, tx.Estado);
            await LimpiarAsync(ctx, ordenId);
        }

        [Fact]
        public async Task PagoAprobado_TransaccionFallidaPorRed_PedidoPendiente_SeActivaSinReembolso()
        {
            if (string.IsNullOrWhiteSpace(Conexion)) return;
            var (ctx, servicio, proveedor) = Crear();
            var (ordenId, txId) = await SembrarAsync(ctx, TipoEstadoOrden.PendientePago, TipoEstadoTransaccion.Fallida);

            var r = await servicio.AplicarResultadoProveedorAsync(Aprobado(txId));

            Assert.True(r.Exito);
            Assert.Equal(0, proveedor.Reembolsos);
            var orden = await ctx.Ordenes.AsNoTracking().FirstAsync(o => o.OrdenId == ordenId);
            Assert.Equal(TipoEstadoOrden.Pagada, orden.Estado);
            var tx = await ctx.Transacciones.AsNoTracking().FirstAsync(t => t.TransaccionId == txId);
            Assert.Equal(TipoEstadoTransaccion.Completada, tx.Estado);
            await LimpiarAsync(ctx, ordenId);
        }

        [Fact]
        public async Task PagoAprobado_DejaLaOrdenPagadaYLasTiendasSinPreparar()
        {
            if (string.IsNullOrWhiteSpace(Conexion)) return;
            var (ctx, servicio, _) = Crear();
            var (ordenId, txId) = await SembrarAsync(ctx, TipoEstadoOrden.PendientePago, TipoEstadoTransaccion.Pendiente);
            var vendedorId = await ctx.Vendedores.Select(v => v.VendedorId).FirstAsync();
            ctx.Subordenes.Add(new TiendaVirtual.Dominio.Modelo.VentaXqm.Suborden
            {
                SubordenId = Guid.NewGuid(),
                OrdenId = ordenId,
                VendedorId = vendedorId,
                NumeroSuborden = "SUB-PRUEBA-" + ordenId.ToString("N")[..8],
                Estado = TipoEstadoSuborden.Pendiente,
                Subtotal = 50m,
            });
            await ctx.SaveChangesAsync();
            ctx.ChangeTracker.Clear();

            var r = await servicio.AplicarResultadoProveedorAsync(Aprobado(txId));

            Assert.True(r.Exito);
            var orden = await ctx.Ordenes.AsNoTracking().Include(o => o.Subordenes).FirstAsync(o => o.OrdenId == ordenId);
            Assert.Equal(TipoEstadoOrden.Pagada, orden.Estado);
            Assert.All(orden.Subordenes, s => Assert.Equal(TipoEstadoSuborden.Pendiente, s.Estado));
            Assert.DoesNotContain(
                await ctx.OrdenesHistorial.AsNoTracking().Where(h => h.OrdenId == ordenId).ToListAsync(),
                h => h.Estado == TipoEstadoSuborden.EnPreparacion.GetDescription());
            await ctx.Subordenes.Where(s => s.OrdenId == ordenId).ExecuteDeleteAsync();
            await LimpiarAsync(ctx, ordenId);
        }

        // ── Infraestructura ───────────────────────────────────────────────
        private static ResultadoPagoVerificadoDto Aprobado(Guid txId) => new()
        {
            TransaccionId = txId,
            IdPagoExterno = "MP-PRUEBA-1",
            Exitoso = true,
            MontoConfirmado = 50m,
            Moneda = "PEN",
            MetodoPago = "visa",
            EstadoExterno = "approved",
            RespuestaCruda = "{}",
        };

        private static (TiendaVirtualDbContext, OrdenPagoServicio, ProveedorFalso) Crear()
        {
            var ctx = new TiendaVirtualDbContext(new DbContextOptionsBuilder<TiendaVirtualDbContext>()
                .UseNpgsql(Conexion).Options);
            var proveedor = new ProveedorFalso();
            var servicio = new OrdenPagoServicio(
                ctx, new NotificacionServicioFalso(), new FabricaFalsa(proveedor),
                null!, null!, new EmailServicioFalso(),
                Options.Create(new IzipayOpciones()), Options.Create(new MercadoPagoOpciones()),
                new EntornoFalso(), new ConfigurationBuilder().Build(),
                NullLogger<OrdenPagoServicio>.Instance);
            return (ctx, servicio, proveedor);
        }

        private static async Task<(Guid OrdenId, Guid TxId)> SembrarAsync(
            TiendaVirtualDbContext ctx, TipoEstadoOrden estadoOrden, TipoEstadoTransaccion estadoTx)
        {
            var clienteId = await ctx.Usuarios.Select(u => u.UsuarioId).FirstAsync();
            var ordenId = Guid.NewGuid();
            var txId = Guid.NewGuid();
            ctx.Ordenes.Add(new TiendaVirtual.Dominio.Modelo.VentaXqm.Orden
            {
                OrdenId = ordenId,
                NumeroOrden = "ORD-PRUEBA-" + ordenId.ToString("N")[..8],
                ClienteId = clienteId,
                CorreoCliente = "prueba@example.com",
                DireccionEnvio = "{}",
                ModalidadEntrega = "domicilio",
                Estado = estadoOrden,
                Fecha = DateTime.UtcNow,
                Subtotal = 50m,
                Total = 50m,
            });
            ctx.Transacciones.Add(new TiendaVirtual.Dominio.Modelo.PagoXqm.Transaccion
            {
                TransaccionId = txId,
                OrdenId = ordenId,
                UsuarioId = clienteId,
                Proveedor = CodigoProveedorPago.MercadoPago,
                Tipo = TipoTransaccion.PagoOrden,
                Monto = 50m,
                Estado = estadoTx,
                Fecha = DateTime.UtcNow,
            });
            await ctx.SaveChangesAsync();
            ctx.ChangeTracker.Clear();
            return (ordenId, txId);
        }

        private static async Task LimpiarAsync(TiendaVirtualDbContext ctx, Guid ordenId)
        {
            await ctx.OrdenesHistorial.Where(h => h.OrdenId == ordenId).ExecuteDeleteAsync();
            await ctx.Transacciones.Where(t => t.OrdenId == ordenId).ExecuteDeleteAsync();
            await ctx.Ordenes.Where(o => o.OrdenId == ordenId).ExecuteDeleteAsync();
        }

        private sealed class ProveedorFalso : IProveedorPagoServicio
        {
            public int Reembolsos;
            public string CodigoProveedor => CodigoProveedorPago.MercadoPago;
            public Task<ResultadoReembolsoDto> ReembolsarAsync(string idPagoExterno, decimal? montoParcial = null, CancellationToken cancellationToken = default)
            {
                Interlocked.Increment(ref Reembolsos);
                return Task.FromResult(new ResultadoReembolsoDto { Exitoso = true });
            }
            public Task<PreparacionCheckoutResultado> PrepararCheckoutAsync(PreparacionCheckoutSolicitud solicitud, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<ResultadoPagoDto> CrearPagoAsync(SolicitudPagoDto solicitud, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<EstadoPagoDto> ConsultarPagoAsync(string idPagoExterno, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<bool> ValidarFirmaWebhookAsync(IReadOnlyDictionary<string, string> headers, IReadOnlyDictionary<string, string> query, string cuerpoCrudo, CancellationToken cancellationToken = default) => Task.FromResult(false);
            public Task<bool> CancelarPagoAsync(string idPagoExterno, CancellationToken cancellationToken = default) => Task.FromResult(true);
        }

        private sealed class FabricaFalsa(IProveedorPagoServicio p) : IProveedorPagoFactory
        {
            public IProveedorPagoServicio ObtenerActivo() => p;
            public IProveedorPagoServicio ObtenerPorCodigo(string codigoProveedor) => p;
        }

        private sealed class EntornoFalso : IHostEnvironment
        {
            public string EnvironmentName { get; set; } = "Development";
            public string ApplicationName { get; set; } = "Pruebas";
            public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        }
    }
}
