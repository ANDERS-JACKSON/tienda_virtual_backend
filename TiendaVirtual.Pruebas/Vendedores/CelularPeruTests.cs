using TiendaVirtual.Dominio.Utilidad;
using Xunit;

namespace TiendaVirtual.Pruebas.Vendedores
{
    /// <summary>Yape y WhatsApp: 9 dígitos que empiezan con 9.</summary>
    public class CelularPeruTests
    {
        [Theory]
        [InlineData("987654321", "987654321")]
        [InlineData("987 654 321", "987654321")]
        [InlineData("+51 987 654 321", "987654321")]
        [InlineData("51987654321", "987654321")]
        [InlineData("987-654-321", "987654321")]
        public void Validos_SeNormalizan(string entrada, string esperado)
        {
            Assert.True(CelularPeru.TryNormalizar(entrada, out var n));
            Assert.Equal(esperado, n);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Vacio_EsOpcional(string? entrada)
        {
            Assert.True(CelularPeru.TryNormalizar(entrada, out var n));
            Assert.Null(n);
        }

        [Theory]
        [InlineData("98765432")]      // 8 dígitos
        [InlineData("9876543210")]    // 10 dígitos
        [InlineData("887654321")]     // no empieza con 9
        [InlineData("01987654321")]   // prefijo raro
        [InlineData("abcdefghi")]
        [InlineData("٩٨٧٦٥٤٣٢١")]     // dígitos no latinos
        public void Invalidos_SeRechazan(string entrada)
        {
            Assert.False(CelularPeru.TryNormalizar(entrada, out _));
        }
    }
}
