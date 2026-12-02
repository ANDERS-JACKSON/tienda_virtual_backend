namespace TiendaVirtual.Dominio.Utilidad
{
    /// <summary>
    /// Validación única de enlaces configurables por el admin (menú, carrusel, franjas).
    /// Acepta rutas internas ("/catalogo") o URLs https absolutas. Rechaza
    /// javascript:, data:, URLs relativas al protocolo ("//sitio") y barras invertidas
    /// (evita XSS almacenado y redirecciones abiertas).
    /// </summary>
    public static class EnlaceSeguro
    {
        public static bool EsValido(string? url, bool permitirHttp = false)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            var v = url.Trim();
            if (v.Length > 500 || v.Any(char.IsControl)) return false;

            if (v.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                (permitirHttp && v.StartsWith("http://", StringComparison.OrdinalIgnoreCase)))
            {
                return Uri.TryCreate(v, UriKind.Absolute, out var uri)
                    && (uri.Scheme == Uri.UriSchemeHttps || (permitirHttp && uri.Scheme == Uri.UriSchemeHttp))
                    && !string.IsNullOrEmpty(uri.Host);
            }

            return v.StartsWith('/')
                && !v.StartsWith("//", StringComparison.Ordinal)
                && !v.Contains('\\')
                && !v.Split('?', '#')[0].Contains(':');
        }
    }
}
