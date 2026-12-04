using TiendaVirtual.Dominio.Modelo.VendedorXqm;
using TiendaVirtual.Dominio.Servicios.VendedorXqm;
using TiendaVirtual.Dominio.Servicios.VendedorXqm.Implementacion;
using Xunit;

namespace TiendaVirtual.Pruebas.Vendedores
{
    public class PerfilTiendaRequisitosTests
    {
        private static Vendedor Completo() => new()
        {
            NombreTienda = "Tejidos Kuélap",
            SlugTienda = "tejidos-kuelap",
            LogoUrl = "tiendas/logo",
            Biografia = "Tejemos a mano con lana de alpaca desde hace veinte años.",
            NumeroWhatsapp = "987654321",
            DistritoId = "010101",
            Direccion = "Jr. Ayacucho 456",
        };

        [Fact]
        public void PerfilCompleto_NoTieneFaltantes()
        {
            Assert.Empty(PerfilTiendaRequisitos.Faltantes(Completo()));
        }

        [Fact]
        public void RecienRegistrado_PideLogoDescripcionWhatsappUbicacionYDireccion()
        {
            var v = new Vendedor { NombreTienda = "Tejidos Kuélap", SlugTienda = "tejidos-kuelap" };

            var faltan = PerfilTiendaRequisitos.Faltantes(v);

            Assert.Equal(5, faltan.Count);
            Assert.Contains(faltan, f => f.StartsWith("Logo"));
            Assert.Contains(faltan, f => f.StartsWith("Descripción"));
            Assert.Contains(faltan, f => f.StartsWith("WhatsApp"));
            Assert.Contains(faltan, f => f.StartsWith("Ubicación"));
            Assert.Contains(faltan, f => f.StartsWith("Dirección"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("   ")]
        [InlineData("Jr 4")]
        public void SinDireccionExacta_FaltaDireccion(string? direccion)
        {
            var v = Completo();
            v.Direccion = direccion;
            Assert.Contains(PerfilTiendaRequisitos.Faltantes(v), f => f.StartsWith("Dirección"));
        }

        [Fact]
        public void AplicarDireccion_LimpiaEspaciosYSaltos()
        {
            var v = Completo();
            var error = VendedorServicio.AplicarDireccion(v, "  Jr.  Ayacucho\n 456 ","  frente a la   plaza ");
            Assert.Null(error);
            Assert.Equal("Jr. Ayacucho 456", v.Direccion);
            Assert.Equal("frente a la plaza", v.ReferenciaDireccion);
        }

        [Fact]
        public void AplicarDireccion_NullConservaYVaciaQuita()
        {
            var v = Completo();
            v.ReferenciaDireccion = "2.º piso";
            Assert.Null(VendedorServicio.AplicarDireccion(v, null, ""));
            Assert.Equal("Jr. Ayacucho 456", v.Direccion);
            Assert.Null(v.ReferenciaDireccion);
        }

        [Fact]
        public void AplicarDireccion_MuyCorta_Error()
        {
            var v = Completo();
            Assert.NotNull(VendedorServicio.AplicarDireccion(v, "Jr 4", null));
            Assert.Equal("Jr. Ayacucho 456", v.Direccion);
        }

        [Theory]
        [InlineData("12345678")]
        [InlineData("887654321")]
        [InlineData("")]
        public void WhatsappInvalido_FaltaWhatsapp(string numero)
        {
            var v = Completo();
            v.NumeroWhatsapp = numero;
            Assert.Contains(PerfilTiendaRequisitos.Faltantes(v), f => f.StartsWith("WhatsApp"));
        }

        [Fact]
        public void DescripcionCorta_NoAlcanza()
        {
            var v = Completo();
            v.Biografia = "Tienda de tejidos";
            Assert.Contains(PerfilTiendaRequisitos.Faltantes(v), f => f.StartsWith("Descripción"));
        }
    }
}
