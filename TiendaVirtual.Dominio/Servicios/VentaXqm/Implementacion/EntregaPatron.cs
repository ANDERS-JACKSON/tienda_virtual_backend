using System;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Modelo.VentaXqm;

namespace TiendaVirtual.Dominio.Servicios.VentaXqm.Implementacion
{
    /// <summary>
    /// Reglas de entrega del patrón digital, compartidas por el detalle del pedido y los correos.
    /// </summary>
    internal static class EntregaPatron
    {
        /// <summary>
        /// El archivo sólo se entrega con la orden pagada o en un estado posterior legítimo.
        /// Lista explícita: Cancelada (6) y Disputada (7) son mayores que Pagada (2) y NO dan acceso.
        /// </summary>
        public static bool PuedeDescargar(TipoEstadoOrden estado) =>
            estado is TipoEstadoOrden.Pagada
                or TipoEstadoOrden.EnPreparacion
                or TipoEstadoOrden.EnCamino
                or TipoEstadoOrden.Entregada;

        /// <summary>
        /// Copia guardada al comprar; si la tienda adjuntó el archivo después, el actual del
        /// producto (requiere Variante.Producto cargado).
        /// </summary>
        public static string? Archivo(ItemOrden item)
        {
            if (item.TipoProducto != TipoProducto.Patron) return null;
            return string.IsNullOrWhiteSpace(item.ArchivoPatronUrl)
                ? item.Variante?.Producto?.ArchivoPatronUrl
                : item.ArchivoPatronUrl;
        }

        /// <summary>"Google Drive", "Dropbox"… para un enlace externo; null si es un PDF propio.</summary>
        public static string? OrigenEnlace(string? url)
        {
            if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
                return null;
            var host = uri.Host.ToLowerInvariant();
            if (host.StartsWith("www.", StringComparison.Ordinal)) host = host[4..];
            if (host.EndsWith("cloudinary.com", StringComparison.Ordinal)) return null;
            if (host.EndsWith("drive.google.com", StringComparison.Ordinal) || host.EndsWith("docs.google.com", StringComparison.Ordinal))
                return "Google Drive";
            if (host.EndsWith("dropbox.com", StringComparison.Ordinal)) return "Dropbox";
            if (host.EndsWith("onedrive.live.com", StringComparison.Ordinal) || host == "1drv.ms" || host.EndsWith("sharepoint.com", StringComparison.Ordinal))
                return "OneDrive";
            return host;
        }
    }
}
