using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Servicios.SoporteXqm;

namespace TiendaVirtual.Dominio.Servicios.VentaXqm.Implementacion
{
    public sealed class NotificadorCorreoPedido : INotificadorCorreoPedido
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<NotificadorCorreoPedido> _logger;
        private readonly string _urlTienda;
        private readonly string? _urlMedia;

        public NotificadorCorreoPedido(
            IServiceScopeFactory scopeFactory,
            ILogger<NotificadorCorreoPedido> logger,
            IConfiguration configuration)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
            _urlTienda = (configuration["Tienda:UrlPublica"] ?? "http://localhost:5173").TrimEnd('/');
            _urlMedia = configuration["Media:UrlPublica"];
        }

        public void Encolar(Guid ordenId, PlantillaCorreo plantilla, string? motivo = null, Guid? subordenId = null)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await EnviarAsync(ordenId, plantilla, motivo, subordenId ?? Guid.Empty);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex,
                        "Error enviando correo {Plantilla} de pedido {OrdenId}",
                        plantilla, ordenId);
                }
            });
        }

        private async Task EnviarAsync(Guid ordenId, PlantillaCorreo plantilla, string? motivo, Guid subordenId)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<TiendaVirtualDbContext>();
            var email = scope.ServiceProvider.GetRequiredService<IEmailServicio>();

            var reclamado = await db.Database.ExecuteSqlInterpolatedAsync($@"
INSERT INTO xqm_venta.correo_pedido_enviado (orden_id, plantilla, suborden_id, enviado_en)
VALUES ({ordenId}, {(int)plantilla}, {subordenId}, NOW())
ON CONFLICT (orden_id, plantilla, suborden_id) DO NOTHING");
            if (reclamado == 0) return;

            var orden = await db.Ordenes.AsNoTracking()
                .Include(o => o.Cliente).ThenInclude(u => u.Persona)
                .Include(o => o.Transacciones)
                .Include(o => o.Historial)
                .Include(o => o.Subordenes).ThenInclude(s => s.Vendedor)
                .Include(o => o.Subordenes).ThenInclude(s => s.Items)
                    .ThenInclude(i => i.Variante!).ThenInclude(v => v.Producto)
                .Include(o => o.Subordenes).ThenInclude(s => s.Envios)
                .AsSplitQuery()
                .FirstOrDefaultAsync(o => o.OrdenId == ordenId);

            var correo = orden?.CorreoCliente ?? orden?.Cliente.Correo;
            if (orden == null || string.IsNullOrWhiteSpace(correo))
            {
                await LiberarAsync(db, ordenId, plantilla, subordenId);
                return;
            }

            var persona = orden.Cliente.Persona;
            var nombre = persona == null
                ? string.Empty
                : $"{persona.Nombres} {persona.ApellidoPaterno} {persona.ApellidoMaterno}".Replace("  ", " ").Trim();
            if (string.IsNullOrWhiteSpace(nombre)) nombre = "Cliente";
            var motivoFinal = string.IsNullOrWhiteSpace(motivo)
                ? (string.IsNullOrWhiteSpace(orden.MotivoCancelacion) ? "El pedido fue cancelado." : orden.MotivoCancelacion)
                : motivo;

            var suborden = subordenId == Guid.Empty ? null : orden.Subordenes.FirstOrDefault(s => s.SubordenId == subordenId);
            var placeholders = ContenidoCorreoPedido.Construir(orden, suborden, _urlTienda, _urlMedia);
            placeholders["cliente"] = nombre;
            placeholders["numeroPedido"] = orden.NumeroOrden;
            placeholders["totalPedido"] = orden.Total.ToString("N2");
            placeholders["motivo"] = motivoFinal;

            var ok = await email.EnviarAsync(correo, nombre, plantilla, placeholders);
            if (!ok)
                await LiberarAsync(db, ordenId, plantilla, subordenId);
        }

        private static Task<int> LiberarAsync(
            TiendaVirtualDbContext db, Guid ordenId, PlantillaCorreo plantilla, Guid subordenId) =>
            db.Database.ExecuteSqlInterpolatedAsync($@"
DELETE FROM xqm_venta.correo_pedido_enviado
WHERE orden_id = {ordenId} AND plantilla = {(int)plantilla} AND suborden_id = {subordenId}");
    }
}
