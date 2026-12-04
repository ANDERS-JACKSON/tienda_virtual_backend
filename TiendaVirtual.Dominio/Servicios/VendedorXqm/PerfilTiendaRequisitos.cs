using System.Collections.Generic;
using System.Linq;
using TiendaVirtual.Dominio.Modelo.VendedorXqm;

namespace TiendaVirtual.Dominio.Servicios.VendedorXqm
{
    /// <summary>
    /// Datos de la tienda que el cliente necesita (quién vende, cómo contactarla y desde dónde
    /// envía). Deben estar completos antes de enviar la verificación.
    /// </summary>
    public static class PerfilTiendaRequisitos
    {
        public const int MinCaracteresDescripcion = 30;
        /// <summary>Lo mínimo para una dirección real: "Jr. X 12".</summary>
        public const int MinCaracteresDireccion = 6;

        public static List<string> Faltantes(Vendedor v)
        {
            var faltan = new List<string>();
            if (string.IsNullOrWhiteSpace(v.NombreTienda) || v.NombreTienda.Trim().Length < 3)
                faltan.Add("Nombre de la tienda");
            if (string.IsNullOrWhiteSpace(v.LogoUrl))
                faltan.Add("Logo de la tienda");
            if (string.IsNullOrWhiteSpace(v.Biografia) || v.Biografia.Trim().Length < MinCaracteresDescripcion)
                faltan.Add($"Descripción de la tienda (mínimo {MinCaracteresDescripcion} caracteres)");
            if (!WhatsappValido(v.NumeroWhatsapp))
                faltan.Add("WhatsApp de contacto");
            if (string.IsNullOrWhiteSpace(v.DistritoId) || v.DistritoId.Trim().Length != 6)
                faltan.Add("Ubicación (departamento, provincia y distrito)");
            if (string.IsNullOrWhiteSpace(v.Direccion) || v.Direccion.Trim().Length < MinCaracteresDireccion)
                faltan.Add("Dirección de la tienda (calle y número)");
            return faltan;
        }

        /// <summary>Quita espacios de más y saltos de línea; null si queda vacío.</summary>
        public static string? LimpiarTexto(string? texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return null;
            return string.Join(' ', texto.Split((char[]?)null, System.StringSplitOptions.RemoveEmptyEntries));
        }

        public static bool WhatsappValido(string? numero) => TiendaVirtual.Dominio.Utilidad.CelularPeru.EsValido(numero);
    }
}
