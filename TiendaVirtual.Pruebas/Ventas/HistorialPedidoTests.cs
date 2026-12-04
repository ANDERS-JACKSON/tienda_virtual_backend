using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio;
using TiendaVirtual.Dominio.Modelo.VentaXqm;
using TiendaVirtual.Dominio.Utilidad;
using Xunit;

namespace TiendaVirtual.Pruebas.Ventas
{
    /// <summary>
    /// El estado de la orden (multitienda) debe seguir al de sus subórdenes y
    /// cada cambio debe quedar en el historial que ven cliente, vendedor y admin.
    /// </summary>
    public class HistorialPedidoTests
    {
        private static TiendaVirtualDbContext Contexto() =>
            new(new DbContextOptionsBuilder<TiendaVirtualDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options);

        private static Orden Orden(TipoEstadoOrden estado, params TipoEstadoSuborden[] subs)
        {
            var orden = new Orden { OrdenId = Guid.NewGuid(), Estado = estado, ModalidadEntrega = "domicilio" };
            foreach (var s in subs)
                orden.Subordenes.Add(new Suborden { SubordenId = Guid.NewGuid(), OrdenId = orden.OrdenId, Estado = s });
            return orden;
        }

        [Fact]
        public void TodasEntregadas_LaOrdenQuedaEntregada()
        {
            using var ctx = Contexto();
            var o = Orden(TipoEstadoOrden.EnCamino, TipoEstadoSuborden.Entregada, TipoEstadoSuborden.Entregada);
            Assert.True(HistorialPedido.RecalcularEstadoOrden(ctx, o));
            Assert.Equal(TipoEstadoOrden.Entregada, o.Estado);
            Assert.Single(ctx.ChangeTracker.Entries<OrdenHistorial>());
        }

        [Fact]
        public void UnaDespachadaYOtraPreparando_QuedaParcial()
        {
            using var ctx = Contexto();
            var o = Orden(TipoEstadoOrden.Pagada, TipoEstadoSuborden.EnCamino, TipoEstadoSuborden.EnPreparacion);
            Assert.True(HistorialPedido.RecalcularEstadoOrden(ctx, o));
            Assert.Equal(TipoEstadoOrden.EnPreparacion, o.Estado);
        }

        [Fact]
        public void TodasDespachadas_QuedaEnCamino_IgnorandoCanceladas()
        {
            using var ctx = Contexto();
            var o = Orden(TipoEstadoOrden.Pagada, TipoEstadoSuborden.EnCamino, TipoEstadoSuborden.Cancelada);
            Assert.True(HistorialPedido.RecalcularEstadoOrden(ctx, o));
            Assert.Equal(TipoEstadoOrden.EnCamino, o.Estado);
        }

        [Theory]
        [InlineData(TipoEstadoOrden.PendientePago)]
        [InlineData(TipoEstadoOrden.Cancelada)]
        [InlineData(TipoEstadoOrden.Disputada)]
        public void NoTocaOrdenesPendientesCanceladasNiDisputadas(TipoEstadoOrden estado)
        {
            using var ctx = Contexto();
            var o = Orden(estado, TipoEstadoSuborden.Entregada);
            Assert.False(HistorialPedido.RecalcularEstadoOrden(ctx, o));
            Assert.Equal(estado, o.Estado);
            Assert.Empty(ctx.ChangeTracker.Entries<OrdenHistorial>());
        }

        [Fact]
        public void SinCambios_NoRegistraHito()
        {
            using var ctx = Contexto();
            var o = Orden(TipoEstadoOrden.Pagada, TipoEstadoSuborden.Pendiente);
            Assert.False(HistorialPedido.RecalcularEstadoOrden(ctx, o));
            Assert.Equal(TipoEstadoOrden.Pagada, o.Estado);
            Assert.Empty(ctx.ChangeTracker.Entries<OrdenHistorial>());
        }

        [Fact]
        public void LaTiendaEmpiezaAPreparar_LaOrdenPasaAEnPreparacion()
        {
            using var ctx = Contexto();
            var o = Orden(TipoEstadoOrden.Pagada, TipoEstadoSuborden.EnPreparacion, TipoEstadoSuborden.Pendiente);
            Assert.True(HistorialPedido.RecalcularEstadoOrden(ctx, o));
            Assert.Equal(TipoEstadoOrden.EnPreparacion, o.Estado);
        }
    }
}
