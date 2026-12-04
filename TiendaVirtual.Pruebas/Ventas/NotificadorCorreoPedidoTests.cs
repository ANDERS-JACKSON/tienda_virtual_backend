using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio;
using TiendaVirtual.Dominio.Servicios.SoporteXqm;
using TiendaVirtual.Dominio.Servicios.VentaXqm.Implementacion;
using Xunit;

namespace TiendaVirtual.Pruebas.Ventas
{
    /// <summary>
    /// Correos de seguimiento al cliente: una vez por pedido y estado (y por tienda),
    /// con el detalle completo y el botón al pedido. Usa PostgreSQL real: solo corre si
    /// TV_PG_PRUEBAS apunta a una COPIA de la base (ver PagoTardioTests).
    /// </summary>
    public class NotificadorCorreoPedidoTests
    {
        private static readonly string? Conexion = Environment.GetEnvironmentVariable("TV_PG_PRUEBAS");

        private sealed class CorreosCapturados : IEmailServicio
        {
            public ConcurrentBag<(PlantillaCorreo Plantilla, Dictionary<string, string> Datos)> Enviados { get; } = new();
            public bool Resultado { get; set; } = true;

            public Task<bool> EnviarAsync(string destinatario, string nombreDestinatario,
                PlantillaCorreo plantilla, Dictionary<string, string> placeholders)
            {
                Enviados.Add((plantilla, placeholders));
                return Task.FromResult(Resultado);
            }

            public Task<bool> EnviarPruebaAsync(string destinatario, string nombreDestinatario) => Task.FromResult(true);

            public Task<bool> EnviarHtmlAsync(string destinatario, string nombreDestinatario, string asunto, string cuerpoHtml)
                => Task.FromResult(true);
        }

        private static (NotificadorCorreoPedido Notificador, CorreosCapturados Correos, TiendaVirtualDbContext Ctx) Crear()
        {
            var opciones = new DbContextOptionsBuilder<TiendaVirtualDbContext>().UseNpgsql(Conexion).Options;
            var correos = new CorreosCapturados();
            var servicios = new ServiceCollection();
            servicios.AddScoped(_ => new TiendaVirtualDbContext(opciones));
            servicios.AddSingleton<IEmailServicio>(correos);
            var configuracion = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Tienda:UrlPublica"] = "https://tienda.example" })
                .Build();
            var notificador = new NotificadorCorreoPedido(
                servicios.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
                NullLogger<NotificadorCorreoPedido>.Instance, configuracion);
            return (notificador, correos, new TiendaVirtualDbContext(opciones));
        }

        private static async Task EsperarAsync(Func<bool> condicion)
        {
            for (var i = 0; i < 100 && !condicion(); i++) await Task.Delay(50);
            await Task.Delay(300);
        }

        [Fact]
        public async Task CorreoDeEstado_SeEnviaUnaVezPorPedidoYTienda_ConDetalleYBoton()
        {
            if (string.IsNullOrWhiteSpace(Conexion)) return;
            var (notificador, correos, ctx) = Crear();
            var suborden = await ctx.Subordenes.AsNoTracking().Where(s => s.Items.Any()).FirstAsync();
            var ordenId = suborden.OrdenId;
            await ctx.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM xqm_venta.correo_pedido_enviado WHERE orden_id = {ordenId}");

            notificador.Encolar(ordenId, PlantillaCorreo.PedidoEnPreparacionCliente, subordenId: suborden.SubordenId);
            notificador.Encolar(ordenId, PlantillaCorreo.PedidoEnPreparacionCliente, subordenId: suborden.SubordenId);
            await EsperarAsync(() => correos.Enviados.Count >= 1);

            var enviado = Assert.Single(correos.Enviados);
            Assert.Equal(PlantillaCorreo.PedidoEnPreparacionCliente, enviado.Plantilla);
            Assert.Contains($"https://tienda.example/pedido/{ordenId}", enviado.Datos["botonPedidoHtml"]);
            Assert.Contains("Artículos", enviado.Datos["detallePedidoHtml"]);
            Assert.Contains("Importe total", enviado.Datos["detallePedidoHtml"]);

            // Otro estado del mismo pedido sí se envía; el mismo estado de otra tienda también.
            notificador.Encolar(ordenId, PlantillaCorreo.PedidoEntregadoCliente, subordenId: suborden.SubordenId);
            notificador.Encolar(ordenId, PlantillaCorreo.PedidoEnPreparacionCliente, subordenId: Guid.NewGuid());
            await EsperarAsync(() => correos.Enviados.Count >= 3);
            Assert.Equal(3, correos.Enviados.Count);

            var filas = await ctx.Database
                .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM xqm_venta.correo_pedido_enviado WHERE orden_id = {ordenId}")
                .SingleAsync();
            Assert.Equal(3, filas);
            await ctx.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM xqm_venta.correo_pedido_enviado WHERE orden_id = {ordenId}");
        }

        [Fact]
        public async Task SiElCorreoFalla_SeLiberaYSePuedeReintentar()
        {
            if (string.IsNullOrWhiteSpace(Conexion)) return;
            var (notificador, correos, ctx) = Crear();
            var ordenId = await ctx.Ordenes.AsNoTracking().Select(o => o.OrdenId).FirstAsync();
            await ctx.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM xqm_venta.correo_pedido_enviado WHERE orden_id = {ordenId}");

            correos.Resultado = false;
            notificador.Encolar(ordenId, PlantillaCorreo.PedidoPagadoCliente);
            await EsperarAsync(() => correos.Enviados.Count >= 1);
            correos.Resultado = true;
            notificador.Encolar(ordenId, PlantillaCorreo.PedidoPagadoCliente);
            await EsperarAsync(() => correos.Enviados.Count >= 2);

            Assert.Equal(2, correos.Enviados.Count);
            await ctx.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM xqm_venta.correo_pedido_enviado WHERE orden_id = {ordenId}");
        }
    }
}
