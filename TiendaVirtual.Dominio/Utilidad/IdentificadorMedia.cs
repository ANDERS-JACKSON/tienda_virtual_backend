using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TiendaVirtual.Dominio.Utilidad
{
    /// <summary>
    /// Valida la ruta que el cliente intenta persistir.
    /// Acepta una ruta relativa generada por el API (productos/…, patrones/….pdf,
    /// privado/kyc/….jpg) y, por datos viejos, una URL https de res.cloudinary.com.
    /// Rechaza javascript:, data: y cualquier otro host.
    /// </summary>
    public static class IdentificadorMedia
    {
        public const int LongitudMaxima = 500;
        public const string MensajeError = "El archivo o imagen no es válido.";

        private static readonly Regex PublicIdValido = new(
            @"^[A-Za-z0-9][A-Za-z0-9_./-]*$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public static bool EsValido(string? valor)
        {
            if (string.IsNullOrWhiteSpace(valor))
                return false;

            var v = valor.Trim();
            if (v.Length > LongitudMaxima)
                return false;
            if (v.Contains("..", StringComparison.Ordinal))
                return false;
            if (v.IndexOfAny([' ', '<', '>', '"', '\'', '\n', '\r', '\t']) >= 0)
                return false;

            if (v.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)
                || v.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
                || v.StartsWith("vbscript:", StringComparison.OrdinalIgnoreCase)
                || v.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
                return false;

            if (v.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                if (!Uri.TryCreate(v, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                    return false;
                return uri.Host.Equals("res.cloudinary.com", StringComparison.OrdinalIgnoreCase)
                    || uri.Host.EndsWith(".cloudinary.com", StringComparison.OrdinalIgnoreCase);
            }

            if (v.Contains(':', StringComparison.Ordinal))
                return false;

            return PublicIdValido.IsMatch(v);
        }

        /// <summary>
        /// Archivo de un patrón digital: un PDF subido a la plataforma (ruta interna) o un
        /// enlace externo https (Google Drive, Dropbox, etc.). Sin credenciales en la URL ni
        /// direcciones locales.
        /// </summary>
        public static bool EsArchivoPatronValido(string? valor)
        {
            if (EsValido(valor)) return true;
            if (string.IsNullOrWhiteSpace(valor)) return false;

            var v = valor.Trim();
            if (v.Length > LongitudMaxima || v.IndexOfAny([' ', '<', '>', '"', '\'', '\n', '\r', '\t']) >= 0)
                return false;
            if (!Uri.TryCreate(v, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                return false;
            if (!string.IsNullOrEmpty(uri.UserInfo) || !uri.IsDefaultPort)
                return false;

            var host = uri.Host;
            if (uri.HostNameType != UriHostNameType.Dns || !host.Contains('.', StringComparison.Ordinal))
                return false;
            if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
                || host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase))
                return false;
            return true;
        }

        public static bool EsArchivoPatronValidoOVacio(string? valor) =>
            string.IsNullOrWhiteSpace(valor) || EsArchivoPatronValido(valor);

        public const string MensajeErrorPatron =
            "El archivo del patrón debe ser un PDF subido o un enlace https válido (por ejemplo, de Google Drive).";

        public static bool EsValidoOVacio(string? valor) =>
            string.IsNullOrWhiteSpace(valor) || EsValido(valor);

        /// <summary>
        /// URL absoluta para un &lt;img&gt; de correo.
        /// Ruta sin extensión → {base}/media/{ruta}-sm.webp.
        /// Ruta con extensión pública → {base}/media/{ruta}.
        /// privado/ no se publica en el correo. Una URL https de Cloudinary se deja igual.
        /// </summary>
        public static string? UrlEntregaImagen(string? identificador, string? basePublica, int lado = 128)
        {
            if (string.IsNullOrWhiteSpace(identificador) || !EsValido(identificador))
                return null;

            var v = identificador.Trim().TrimStart('/');
            if (v.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return v;
            if (v.StartsWith("privado/", StringComparison.OrdinalIgnoreCase))
                return null;

            var baseUrl = NormalizarBasePublica(basePublica);
            if (baseUrl == null)
                return null;

            _ = lado;
            if (TieneExtension(v))
                return $"{baseUrl}/media/{v}";

            return $"{baseUrl}/media/{v}-sm.webp";
        }

        /// <summary>
        /// URL absoluta de un PDF de patrón. Null si la ruta es privada o falta la base pública.
        /// </summary>
        public static string? UrlEntregaArchivo(string? identificador, string? basePublica)
        {
            if (string.IsNullOrWhiteSpace(identificador) || !EsArchivoPatronValido(identificador))
                return null;

            var v = identificador.Trim().TrimStart('/');
            if (v.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return v;
            if (v.StartsWith("privado/", StringComparison.OrdinalIgnoreCase))
                return null;

            var baseUrl = NormalizarBasePublica(basePublica);
            if (baseUrl == null)
                return null;

            return $"{baseUrl}/media/{v}";
        }

        private static bool TieneExtension(string ruta)
        {
            var nombre = ruta.Split('/').LastOrDefault() ?? ruta;
            return nombre.Contains('.', StringComparison.Ordinal);
        }

        private static string? NormalizarBasePublica(string? basePublica)
        {
            if (string.IsNullOrWhiteSpace(basePublica))
                return null;

            var b = basePublica.Trim().TrimEnd('/');
            if (!Uri.TryCreate(b, UriKind.Absolute, out var uri))
                return null;
            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                return null;
            if (!string.IsNullOrEmpty(uri.UserInfo))
                return null;

            return b;
        }

        public static bool ListaValida(IEnumerable<string>? items) =>
            items == null || items.All(EsValido);

        /// <summary>
        /// FotosProductos llega como JSON de public_ids (FormularioVerificacion).
        /// Vacío es válido; JSON malformado o ítems inválidos, no.
        /// </summary>
        public static bool JsonListaValida(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return true;

            try
            {
                var lista = JsonSerializer.Deserialize<List<string>>(json);
                return ListaValida(lista);
            }
            catch (JsonException)
            {
                return false;
            }
        }
    }
}
