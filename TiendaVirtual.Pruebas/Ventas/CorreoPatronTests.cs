using System;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Modelo.CatalogoXqm;
using TiendaVirtual.Dominio.Modelo.VendedorXqm;
using TiendaVirtual.Dominio.Modelo.VentaXqm;
using TiendaVirtual.Dominio.Servicios.VentaXqm.Implementacion;
using Xunit;

namespace TiendaVirtual.Pruebas.Ventas
{
    /// <summary>El correo del pedido entrega el patrón (PDF o enlace) sólo con la orden pagada.</summary>
    public class CorreoPatronTests
    {
        private const string UrlMedia = "https://api.ejemplo.pe";

        private static Orden Orden(TipoEstadoOrden estado, string? copiaItem, string? archivoProducto = null)
        {
            var ordenId = Guid.NewGuid();
            var suborden = new Suborden
            {
                SubordenId = Guid.NewGuid(),
                OrdenId = ordenId,
                NumeroSuborden = "SO-1",
                Estado = TipoEstadoSuborden.Pendiente,
                Vendedor = new Vendedor { NombreTienda = "Tienda Lana", SlugTienda = "tienda-lana", NumeroWhatsapp = "987654321", UbicacionDistrito = "Chachapoyas", UbicacionProvincia = "Chachapoyas", UbicacionDepartamento = "Amazonas", Direccion = "Jr. Ayacucho 456", ReferenciaDireccion = "frente a la plaza" },
            };
            suborden.Items.Add(new ItemOrden
            {
                ItemOrdenId = Guid.NewGuid(),
                SubordenId = suborden.SubordenId,
                NombreProducto = "Patrón chalina",
                Cantidad = 1,
                PrecioUnitario = 20,
                TotalLinea = 20,
                TipoProducto = TipoProducto.Patron,
                ArchivoPatronUrl = copiaItem,
                Variante = archivoProducto == null
                    ? null
                    : new VarianteProducto { Producto = new Producto { Tipo = TipoProducto.Patron, ArchivoPatronUrl = archivoProducto } },
            });
            var orden = new Orden
            {
                OrdenId = ordenId,
                NumeroOrden = "ORD-1",
                CorreoCliente = "cliente@ejemplo.pe",
                DireccionEnvio = "{}",
                Estado = estado,
                Fecha = DateTime.UtcNow,
                Subtotal = 20,
                Total = 20,
            };
            orden.Subordenes.Add(suborden);
            return orden;
        }

        private static string Html(Orden orden) =>
            ContenidoCorreoPedido.Construir(orden, null, "https://tienda.ejemplo.pe", UrlMedia)["detallePedidoHtml"];

        [Fact]
        public void Pagada_ConPdfSubido_IncluyeBotonDescargarYEnlace()
        {
            var html = Html(Orden(TipoEstadoOrden.Pagada, "patrones/abc.pdf"));

            Assert.Contains("Tu patrón digital", html);
            Assert.Contains("https://api.ejemplo.pe/media/patrones/abc.pdf", html);
            Assert.Contains("Descargar PDF", html);
            Assert.Contains("Si el botón no funciona", html);
        }

        [Fact]
        public void Pagada_ConEnlaceDeDrive_IncluyeBotonAbrirEnGoogleDrive()
        {
            var html = Html(Orden(TipoEstadoOrden.EnPreparacion, "https://drive.google.com/file/d/xyz/view"));

            Assert.Contains("https://drive.google.com/file/d/xyz/view", html);
            Assert.Contains("Abrir en Google Drive", html);
        }

        [Fact]
        public void Pagada_SinCopia_UsaElArchivoActualDelProducto()
        {
            var html = Html(Orden(TipoEstadoOrden.Pagada, null, "patrones/nuevo.pdf"));

            Assert.Contains("https://api.ejemplo.pe/media/patrones/nuevo.pdf", html);
        }

        [Fact]
        public void Pagada_SinArchivo_AvisaQueLaTiendaLoPrepara()
        {
            var html = Html(Orden(TipoEstadoOrden.Pagada, null));

            Assert.Contains("La tienda está preparando el archivo", html);
        }

        [Theory]
        [InlineData(TipoEstadoOrden.PendientePago)]
        [InlineData(TipoEstadoOrden.Cancelada)]
        [InlineData(TipoEstadoOrden.Disputada)]
        public void NoPagada_NoExponeElArchivo(TipoEstadoOrden estado)
        {
            var html = Html(Orden(estado, "patrones/secreto.pdf"));

            Assert.DoesNotContain("secreto.pdf", html);
            Assert.DoesNotContain("Tu patrón digital", html);
        }

        [Fact]
        public void Correo_MuestraUbicacionYWhatsappDeLaTienda()
        {
            var html = Html(Orden(TipoEstadoOrden.Pagada, "patrones/abc.pdf"));

            Assert.Contains("Envía desde Chachapoyas, Amazonas", html);
            Assert.Contains("https://wa.me/51987654321?text=", html);
            Assert.Contains("WhatsApp 987 654 321", html);
            Assert.Contains("Dirección: Jr. Ayacucho 456 (Ref.: frente a la plaza)", html);
        }

        [Fact]
        public void PatronSinArchivo_OfreceEscribirleALaTienda()
        {
            var html = Html(Orden(TipoEstadoOrden.Pagada, null));

            Assert.Contains("Escríbele a la tienda por WhatsApp", html);
        }
    }
}
