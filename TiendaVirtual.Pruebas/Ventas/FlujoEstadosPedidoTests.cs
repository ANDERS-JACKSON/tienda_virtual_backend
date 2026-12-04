using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio;
using TiendaVirtual.Dominio.Modelo.SeguridadXqm;
using TiendaVirtual.Dominio.Modelo.VendedorXqm;
using TiendaVirtual.Dominio.Modelo.VentaXqm;
using TiendaVirtual.Dominio.Servicios.VentaXqm;
using TiendaVirtual.Dominio.Servicios.VentaXqm.Implementacion;
using TiendaVirtual.Pruebas.Fakes;
using Xunit;

namespace TiendaVirtual.Pruebas.Ventas
{
    /// <summary>
    /// Tras el pago la tienda empieza en «Pendiente»: solo el vendedor la pasa a
    /// «En preparación», y cada avance avisa al cliente una vez por tienda.
    /// </summary>
    public class FlujoEstadosPedidoTests
    {
        private sealed class CorreosRegistrados : INotificadorCorreoPedido
        {
            public List<(PlantillaCorreo Plantilla, Guid? SubordenId)> Enviados { get; } = new();
            public void Encolar(Guid ordenId, PlantillaCorreo plantilla, string? motivo = null, Guid? subordenId = null)
                => Enviados.Add((plantilla, subordenId));
        }

        private static (OrdenServicio Servicio, TiendaVirtualDbContext Contexto, CorreosRegistrados Correos, Guid VendedorUsuarioId, Guid SubordenId)
            Preparar(TipoEstadoOrden estadoOrden)
        {
            var contexto = new TiendaVirtualDbContext(new DbContextOptionsBuilder<TiendaVirtualDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
            var vendedor = new Vendedor
            {
                VendedorId = 1,
                UsuarioId = Guid.NewGuid(),
                NombreTienda = "Tienda de prueba",
                SlugTienda = "tienda-de-prueba",
                Estado = TipoEstadoVendedor.Activo,
            };
            var persona = new Persona { PersonaId = Guid.NewGuid(), Nombres = "Cliente" };
            var cliente = new Usuario
            {
                UsuarioId = Guid.NewGuid(),
                PersonaId = persona.PersonaId,
                Correo = "cliente@example.com",
                Contrasena = "x",
            };
            var ordenId = Guid.NewGuid();
            var suborden = new Suborden
            {
                SubordenId = Guid.NewGuid(),
                OrdenId = ordenId,
                VendedorId = vendedor.VendedorId,
                NumeroSuborden = "SO-0001",
                Estado = TipoEstadoSuborden.Pendiente,
            };
            var orden = new Orden
            {
                OrdenId = ordenId,
                NumeroOrden = "OR-0001",
                ClienteId = cliente.UsuarioId,
                CorreoCliente = "cliente@example.com",
                DireccionEnvio = "{}",
                Estado = estadoOrden,
                Fecha = DateTime.UtcNow,
            };
            orden.Subordenes.Add(suborden);
            contexto.Personas.Add(persona);
            contexto.Usuarios.Add(cliente);
            contexto.Vendedores.Add(vendedor);
            contexto.Ordenes.Add(orden);
            contexto.SaveChanges();

            var correos = new CorreosRegistrados();
            var servicio = new OrdenServicio(
                contexto, new NotificacionServicioFalso(), NullLogger<OrdenServicio>.Instance, correos);
            return (servicio, contexto, correos, vendedor.UsuarioId, suborden.SubordenId);
        }

        [Fact]
        public async Task VendedorMarcaEnPreparacion_LaOrdenAvanzaYElClienteRecibeUnCorreoDeEsaTienda()
        {
            var (servicio, contexto, correos, usuarioId, subordenId) = Preparar(TipoEstadoOrden.Pagada);

            var r = await servicio.CambiarEstadoSubordenAsync(usuarioId, subordenId, TipoEstadoSuborden.EnPreparacion);

            Assert.True(r.Exito);
            var orden = await contexto.Ordenes.Include(o => o.Subordenes).SingleAsync();
            Assert.Equal(TipoEstadoOrden.EnPreparacion, orden.Estado);
            Assert.Equal(TipoEstadoSuborden.EnPreparacion, orden.Subordenes.Single().Estado);
            Assert.Equal((PlantillaCorreo.PedidoEnPreparacionCliente, (Guid?)subordenId), Assert.Single(correos.Enviados));
        }

        [Fact]
        public async Task SinPagoConfirmado_LaTiendaNoPuedeEmpezarAPreparar()
        {
            var (servicio, contexto, correos, usuarioId, subordenId) = Preparar(TipoEstadoOrden.PendientePago);

            var r = await servicio.CambiarEstadoSubordenAsync(usuarioId, subordenId, TipoEstadoSuborden.EnPreparacion);

            Assert.False(r.Exito);
            Assert.Equal(TipoEstadoSuborden.Pendiente, (await contexto.Subordenes.SingleAsync()).Estado);
            Assert.Empty(correos.Enviados);
        }
    }
}
