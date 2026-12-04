using System.Linq;

namespace TiendaVirtual.Dominio.Utilidad
{
    /// <summary>
    /// Celular peruano (Yape, WhatsApp): 9 dígitos que empiezan con 9.
    /// Se guarda como texto (varchar(9) con CHECK en la base): es un identificador, no una
    /// cantidad; como número se perderían ceros a la izquierda y no tendría sentido sumarlo.
    /// </summary>
    public static class CelularPeru
    {
        public const string MensajeError = "Yape y WhatsApp deben ser celulares de 9 dígitos que empiecen con 9.";

        /// <summary>
        /// Acepta "987654321", "987 654 321" o "+51 987 654 321" y devuelve "987654321".
        /// Vacío es válido (campo opcional) y devuelve null.
        /// </summary>
        public static bool TryNormalizar(string? valor, out string? normalizado)
        {
            normalizado = null;
            if (string.IsNullOrWhiteSpace(valor)) return true;
            var digitos = new string(valor.Where(char.IsDigit).ToArray());
            if (digitos.Length == 11 && digitos.StartsWith("51")) digitos = digitos[2..];
            if (!EsValido(digitos)) return false;
            normalizado = digitos;
            return true;
        }

        /// <summary>Exactamente 9 dígitos y empieza con 9.</summary>
        public static bool EsValido(string? numero) =>
            !string.IsNullOrEmpty(numero)
            && numero.Length == 9
            && numero[0] == '9'
            && numero.All(c => c >= '0' && c <= '9');
    }
}
