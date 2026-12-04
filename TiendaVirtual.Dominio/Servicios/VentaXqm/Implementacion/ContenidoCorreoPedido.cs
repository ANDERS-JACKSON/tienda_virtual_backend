using System.Net;
using System.Text;
using System.Text.Json;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Modelo.VentaXqm;
using TiendaVirtual.Dominio.Utilidad;
using TiendaVirtual.Intercambio.Dto.VentaXqm;

namespace TiendaVirtual.Dominio.Servicios.VentaXqm.Implementacion
{
    /// <summary>
    /// Piezas HTML de los correos de pedido al cliente: línea de tiempo, datos de envío,
    /// detalle completo agrupado por tienda y botón «Ver mi pedido». Monocromo.
    /// Requiere la orden con Cliente.Persona, Transacciones, Historial y
    /// Subordenes (Vendedor, MetodoEnvio, Envios, Items → Variante → Producto).
    /// </summary>
    internal static class ContenidoCorreoPedido
    {
        public static Dictionary<string, string> Construir(
            Orden orden, Suborden? suborden, string urlTienda, string? urlMedia)
        {
            var direccion = LeerDireccion(orden.DireccionEnvio);
            var esRecojo = EsRecojo(orden, direccion);

            return new Dictionary<string, string>
            {
                ["lineaTiempoHtml"] = LineaTiempo(orden, esRecojo),
                ["datosEnvioHtml"] = DatosEnvio(suborden),
                ["detallePedidoHtml"] = Detalle(orden, direccion, esRecojo, urlMedia),
                ["botonPedidoHtml"] = Boton($"{urlTienda.TrimEnd('/')}/pedido/{orden.OrdenId}"),
                ["nombreTienda"] = suborden?.Vendedor?.NombreTienda ?? "la tienda",
                ["punto"] = string.IsNullOrWhiteSpace(orden.PuntoRecojoNombre) ? "el punto de recojo" : orden.PuntoRecojoNombre,
            };
        }

        private static DireccionSnapshotDto? LeerDireccion(string json)
        {
            try
            {
                return JsonSerializer.Deserialize<DireccionSnapshotDto>(
                    json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static bool EsRecojo(Orden orden, DireccionSnapshotDto? direccion) =>
            string.Equals(orden.ModalidadEntrega, "recojo", StringComparison.OrdinalIgnoreCase)
            || string.Equals(direccion?.ModalidadEntrega, "recojo", StringComparison.OrdinalIgnoreCase);

        private static string Hora(DateTime utc)
        {
            TimeZoneInfo zona;
            try { zona = TimeZoneInfo.FindSystemTimeZoneById("America/Lima"); }
            catch (TimeZoneNotFoundException) { zona = TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time"); }
            return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zona)
                .ToString("dd/MM/yyyy HH:mm");
        }

        private static string EtiquetaOrden(TipoEstadoOrden estado, bool esRecojo) => estado switch
        {
            TipoEstadoOrden.PendientePago => "Pendiente de pago",
            TipoEstadoOrden.Pagada => "Pagado",
            TipoEstadoOrden.EnPreparacion => "En preparación",
            TipoEstadoOrden.EnCamino => esRecojo ? "Listo para recoger" : "Enviado",
            TipoEstadoOrden.Entregada => "Entregado",
            TipoEstadoOrden.Cancelada => "Cancelado",
            _ => "En disputa",
        };

        private static string EtiquetaSuborden(TipoEstadoSuborden estado, bool esRecojo) => estado switch
        {
            TipoEstadoSuborden.Pendiente => "Pagado",
            TipoEstadoSuborden.EnPreparacion => "En preparación",
            TipoEstadoSuborden.EnCamino => esRecojo ? "Listo para recoger" : "Enviado",
            TipoEstadoSuborden.Entregada => "Entregado",
            TipoEstadoSuborden.Cancelada => "Cancelado",
            _ => "En disputa",
        };

        // ── Línea de tiempo (● hecho, ◉ actual, ○ pendiente) ──
        private static string LineaTiempo(Orden orden, bool esRecojo)
        {
            DateTime? Fecha(TipoEstadoOrden estado, TipoEstadoSuborden? equivalente)
            {
                var claves = new List<string> { estado.GetDescription() };
                if (equivalente != null) claves.Add(equivalente.Value.GetDescription());
                return orden.Historial.Where(h => claves.Contains(h.Estado)).Select(h => (DateTime?)h.Fecha).Min();
            }

            var camino = new (TipoEstadoOrden Estado, string Titulo, DateTime? Fecha)[]
            {
                (TipoEstadoOrden.PendientePago, "Pedido recibido", orden.Fecha),
                (TipoEstadoOrden.Pagada, "Pago confirmado", Fecha(TipoEstadoOrden.Pagada, null)),
                (TipoEstadoOrden.EnPreparacion, "En preparación", Fecha(TipoEstadoOrden.EnPreparacion, TipoEstadoSuborden.EnPreparacion)),
                (TipoEstadoOrden.EnCamino, esRecojo ? "Listo para recoger" : "Enviado", Fecha(TipoEstadoOrden.EnCamino, TipoEstadoSuborden.EnCamino)),
                (TipoEstadoOrden.Entregada, "Entregado", Fecha(TipoEstadoOrden.Entregada, TipoEstadoSuborden.Entregada)),
            };
            var terminal = orden.Estado is TipoEstadoOrden.Cancelada or TipoEstadoOrden.Disputada;

            var html = new StringBuilder("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 22px;border-collapse:collapse;\">");
            void Paso(string marca, string color, bool negrita, string titulo, DateTime? fecha)
            {
                html.Append("<tr><td style=\"padding:3px 8px 3px 0;width:14px;vertical-align:top;color:").Append(color)
                    .Append(";font-size:12px;line-height:18px;\">").Append(marca)
                    .Append("</td><td style=\"padding:3px 0;vertical-align:top;color:").Append(color)
                    .Append(";font-size:13px;line-height:18px;font-weight:").Append(negrita ? "700" : "400").Append(";\">")
                    .Append(WebUtility.HtmlEncode(titulo));
                if (fecha != null)
                    html.Append("<span style=\"font-weight:400;color:#6b6b6b;\"> · ").Append(Hora(fecha.Value)).Append("</span>");
                html.Append("</td></tr>");
            }

            foreach (var paso in camino)
            {
                if (terminal)
                {
                    if (paso.Estado == TipoEstadoOrden.PendientePago || paso.Fecha != null)
                        Paso("●", "#111111", false, paso.Titulo, paso.Fecha);
                }
                else if (paso.Estado < orden.Estado)
                    Paso("●", "#111111", false, paso.Titulo, paso.Fecha);
                else if (paso.Estado == orden.Estado)
                    Paso("◉", "#111111", true, paso.Titulo, paso.Fecha);
                else
                    Paso("○", "#9a9a9a", false, paso.Titulo, null);
            }

            if (terminal)
            {
                var cancelada = orden.Estado == TipoEstadoOrden.Cancelada;
                Paso("◉", cancelada ? "#b42318" : "#111111", true, cancelada ? "Cancelado" : "En disputa",
                    Fecha(orden.Estado, null));
            }
            return html.Append("</table>").ToString();
        }

        // ── Bloques ──
        private static string Fila(string etiqueta, string? valor) =>
            string.IsNullOrWhiteSpace(valor)
                ? ""
                : $"<tr><td style=\"padding:6px 16px 6px 0;color:#555555;vertical-align:top;width:130px;\">{etiqueta}</td><td style=\"padding:6px 0;color:#222222;\">{WebUtility.HtmlEncode(valor)}</td></tr>";

        private static string Bloque(string titulo, string filas) =>
            string.IsNullOrEmpty(filas)
                ? ""
                : "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 14px;border:1px solid #e6e6e6;\">" +
                  $"<tr><td style=\"padding:9px 12px;background:#f0f0f0;font-size:12px;font-weight:700;letter-spacing:0.08em;text-transform:uppercase;color:#222222;\">{titulo}</td></tr>" +
                  $"<tr><td style=\"padding:8px 12px 12px;\"><table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"font-size:14px;\">{filas}</table></td></tr></table>";

        private static string DatosEnvio(Suborden? suborden)
        {
            var envio = suborden?.Envios.OrderByDescending(e => e.EnvioId).FirstOrDefault();
            if (envio == null) return "";
            return Bloque("Datos del envío",
                Fila("Tienda:", suborden!.Vendedor?.NombreTienda) +
                Fila("Transportista:", envio.Transportista) +
                Fila("Seguimiento:", envio.NumeroSeguimiento) +
                Fila("Código de agencia:", envio.CodigoOrdenAgencia) +
                Fila("Clave de recojo:", envio.ClaveRecojo) +
                Fila("Detalles:", envio.Detalles));
        }

        private static string Detalle(Orden orden, DireccionSnapshotDto? direccion, bool esRecojo, string? urlMedia)
        {
            var persona = orden.Cliente?.Persona;
            var nombre = persona == null
                ? orden.CorreoCliente
                : $"{persona.Nombres} {persona.ApellidoPaterno} {persona.ApellidoMaterno}".Replace("  ", " ").Trim();
            var documento = persona?.NumeroDocumento ?? direccion?.DniReceptor;
            var telefono = orden.TelefonoCliente ?? persona?.Telefono ?? direccion?.Telefono;
            var pago = orden.Transacciones
                .OrderByDescending(t => t.Fecha)
                .Select(t => t.MetodoPago)
                .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m));

            var subordenes = orden.Subordenes.OrderBy(s => s.NumeroSuborden).ToList();
            var items = subordenes.SelectMany(s => s.Items).ToList();
            var hayPatron = items.Any(i => i.TipoProducto == TipoProducto.Patron);
            var hayFisico = items.Any(i => i.TipoProducto != TipoProducto.Patron);

            var puedeDescargar = EntregaPatron.PuedeDescargar(orden.Estado);
            var html = new StringBuilder();
            html.Append(Bloque("Información",
                Fila("Pedido:", orden.NumeroOrden) +
                Fila("Fecha:", Hora(orden.Fecha)) +
                Fila("Estado:", EtiquetaOrden(orden.Estado, esRecojo)) +
                Fila("Pago:", pago)));
            html.Append(Bloque("Comprador",
                Fila("Cliente:", nombre) +
                Fila("Documento:", documento) +
                Fila("E-mail:", orden.CorreoCliente) +
                Fila("Teléfono:", telefono)));

            var digital = hayPatron ? "El patrón digital va al correo y se descarga en Mis compras. " : "";
            if (hayFisico && esRecojo)
            {
                html.Append(Bloque("Recojo en punto",
                    Fila("Tipo:", digital + "Retiro en punto. Gratis.") +
                    Fila("Punto:", orden.PuntoRecojoNombre ?? direccion?.PuntoRecojoNombre) +
                    Fila("Dirección:", orden.PuntoRecojoDireccion ?? direccion?.Direccion) +
                    Fila("Horario:", orden.PuntoRecojoHorario ?? direccion?.HorarioRecojo) +
                    Fila("Tu horario:", orden.HorarioRecojoNota ?? direccion?.HorarioNota) +
                    Fila("A nombre de:", direccion?.NombreReceptor) +
                    Fila("Notas:", orden.Notas)));
            }
            else if (hayFisico && direccion != null && !string.IsNullOrWhiteSpace(direccion.Direccion))
            {
                var localidad = string.Join(" - ", new[] { direccion.Distrito, direccion.Provincia, direccion.Departamento }
                    .Where(s => !string.IsNullOrWhiteSpace(s)));
                html.Append(Bloque("Envío a domicilio",
                    Fila("Método:", digital + "Envío a domicilio.") +
                    Fila("Costo:", orden.TotalEnvio > 0 ? $"S/ {orden.TotalEnvio:N2}" : "Se paga en la agencia al recoger.") +
                    Fila("A nombre de:", direccion.NombreReceptor) +
                    Fila("Documento:", direccion.DniReceptor) +
                    Fila("Localidad:", localidad) +
                    Fila("Dirección:", direccion.Direccion) +
                    Fila("Obs.:", direccion.Referencia) +
                    Fila("Notas:", orden.Notas)));
            }
            else if (!hayFisico)
            {
                html.Append(Bloque("Entrega",
                    Fila("Tipo:", "Patrón digital. El PDF se entrega por correo y también queda en Mis compras.")));
            }

            // Orden: información, comprador, entrega, patrón digital y artículos.
            if (hayPatron && puedeDescargar)
                html.Append(PatronesDigitales(subordenes, urlMedia, orden.NumeroOrden));

            html.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 4px;border:1px solid #e6e6e6;\">");
            html.Append("<tr><td colspan=\"3\" style=\"padding:9px 12px;background:#f0f0f0;font-size:12px;font-weight:700;letter-spacing:0.08em;text-transform:uppercase;color:#222222;\">Artículos</td></tr>");
            foreach (var sub in subordenes)
            {
                html.Append("<tr><td colspan=\"3\" style=\"padding:10px 12px;border-top:1px solid #e6e6e6;background:#fafafa;font-size:13px;font-weight:700;\">")
                    .Append(WebUtility.HtmlEncode(sub.Vendedor?.NombreTienda ?? "Tienda"))
                    .Append("<span style=\"font-weight:400;color:#6b6b6b;\"> · ").Append(EtiquetaSuborden(sub.Estado, esRecojo)).Append("</span>")
                    .Append(ContactoTienda(sub.Vendedor, orden.NumeroOrden))
                    .Append("</td></tr>");
                foreach (var item in sub.Items.OrderBy(i => i.ItemOrdenId))
                    FilaArticulo(html, item, urlMedia, puedeDescargar);
            }

            var descuento = orden.DescuentoCupon;
            html.Append(FilaTotal("Subtotal", $"S/ {orden.Subtotal:N2}", false));
            if (descuento > 0)
                html.Append(FilaTotal("Descuento", $"- S/ {descuento:N2}", false));
            html.Append(FilaTotal("Envío",
                orden.TotalEnvio > 0 ? $"S/ {orden.TotalEnvio:N2}" : (esRecojo ? "Gratis" : "Se paga en la agencia"), false));
            html.Append(FilaTotal("Importe total", $"S/ {orden.Total:N2}", true));
            html.Append("</table>");
            return html.ToString();
        }

        private static void FilaArticulo(StringBuilder html, ItemOrden item, string? urlMedia, bool puedeDescargar)
        {
            var variante = string.IsNullOrWhiteSpace(item.NombreVariante) ? "" : $" · {WebUtility.HtmlEncode(item.NombreVariante)}";
            var urlImg = IdentificadorMedia.UrlEntregaImagen(item.ImagenUrl, urlMedia);
            html.Append("<tr><td style=\"padding:12px 8px 12px 12px;border-top:1px solid #eeeeee;width:72px;vertical-align:top;\">");
            if (urlImg != null)
            {
                html.Append("<img src=\"").Append(WebUtility.HtmlEncode(urlImg)).Append("\" width=\"64\" height=\"64\" alt=\"")
                    .Append(WebUtility.HtmlEncode(item.NombreProducto))
                    .Append("\" style=\"display:block;width:64px;height:64px;object-fit:cover;background:#f6f6f6;border:1px solid #eeeeee;\" />");
            }
            else
            {
                html.Append("<div style=\"width:64px;height:64px;background:#f6f6f6;border:1px solid #eeeeee;\"></div>");
            }
            html.Append("</td><td style=\"padding:12px 8px 12px 0;border-top:1px solid #eeeeee;vertical-align:top;\">")
                .Append(WebUtility.HtmlEncode(item.NombreProducto)).Append(variante)
                .Append("<br><span style=\"color:#777777;\">").Append(item.Cantidad).Append(" × S/ ")
                .Append(item.PrecioUnitario.ToString("N2")).Append("</span>");
            if (item.TipoProducto == TipoProducto.Patron)
            {
                html.Append("<br><span style=\"display:inline-block;margin-top:6px;padding:2px 6px;border:1px solid #dddddd;font-size:11px;font-weight:700;letter-spacing:0.06em;text-transform:uppercase;color:#555555;\">Patrón digital</span>");
                var archivo = EntregaPatron.Archivo(item);
                var url = puedeDescargar ? IdentificadorMedia.UrlEntregaArchivo(archivo, urlMedia) : null;
                if (url != null)
                {
                    html.Append("<br><a href=\"").Append(WebUtility.HtmlEncode(url))
                        .Append("\" style=\"display:inline-block;margin-top:8px;padding:8px 14px;background:#222222;color:#ffffff;text-decoration:none;font-size:12px;font-weight:700;letter-spacing:0.04em;\">")
                        .Append(EtiquetaBotonPatron(archivo!)).Append("</a>");
                }
            }
            html.Append("</td><td style=\"padding:12px 12px 12px 0;border-top:1px solid #eeeeee;text-align:right;white-space:nowrap;vertical-align:top;font-weight:600;\">S/ ")
                .Append(item.TotalLinea.ToString("N2")).Append("</td></tr>");
        }

        /// <summary>Según el archivo guardado (no la URL final): un PDF propio también termina en https.</summary>
        /// <summary>Dirección, ubicación y WhatsApp de la tienda bajo su nombre (en gris).</summary>
        private static string ContactoTienda(TiendaVirtual.Dominio.Modelo.VendedorXqm.Vendedor? v, string numeroOrden)
        {
            if (v == null) return "";
            var partes = new List<string>();
            var ubicacion = OrdenServicio.UbicacionTienda(v);
            if (ubicacion != null) partes.Add("Envía desde " + WebUtility.HtmlEncode(ubicacion));
            var wa = EnlaceWhatsapp(v.NumeroWhatsapp, $"Hola {v.NombreTienda}, te escribo por mi pedido {numeroOrden}.");
            if (wa != null)
                partes.Add("<a href=\"" + WebUtility.HtmlEncode(wa) + "\" style=\"color:#222222;font-weight:700;\">WhatsApp " +
                           WebUtility.HtmlEncode(FormatoCelular(v.NumeroWhatsapp!)) + "</a>");
            var direccion = "";
            if (!string.IsNullOrWhiteSpace(v.Direccion))
            {
                direccion = "<br><span style=\"font-size:12px;font-weight:400;color:#6b6b6b;\">Dirección: " +
                            WebUtility.HtmlEncode(v.Direccion.Trim()) +
                            (string.IsNullOrWhiteSpace(v.ReferenciaDireccion)
                                ? ""
                                : " (Ref.: " + WebUtility.HtmlEncode(v.ReferenciaDireccion.Trim()) + ")") +
                            "</span>";
            }
            return (partes.Count == 0
                ? ""
                : "<br><span style=\"font-size:12px;font-weight:400;color:#6b6b6b;\">" + string.Join(" · ", partes) + "</span>") + direccion;
        }

        /// <summary>wa.me con prefijo de Perú; null si el número no es un celular válido.</summary>
        internal static string? EnlaceWhatsapp(string? numero, string mensaje)
        {
            var d = new string((numero ?? "").Where(char.IsDigit).ToArray());
            if (d.Length == 11 && d.StartsWith("51", StringComparison.Ordinal)) d = d[2..];
            if (d.Length != 9 || d[0] != '9') return null;
            return $"https://wa.me/51{d}?text={Uri.EscapeDataString(mensaje)}";
        }

        private static string FormatoCelular(string numero)
        {
            var d = new string(numero.Where(char.IsDigit).ToArray());
            return d.Length == 9 ? $"{d[..3]} {d[3..6]} {d[6..]}" : numero;
        }

        private static string EtiquetaBotonPatron(string archivo)
        {
            var origen = EntregaPatron.OrigenEnlace(archivo);
            return archivo.Trim().StartsWith("https://", StringComparison.OrdinalIgnoreCase) && origen != null
                ? $"Abrir en {WebUtility.HtmlEncode(origen)}"
                : "Descargar PDF";
        }

        /// <summary>Bloque destacado con la descarga de cada patrón (sólo con la orden pagada).</summary>
        private static string PatronesDigitales(List<Suborden> subordenes, string? urlMedia, string numeroOrden)
        {
            var patrones = subordenes
                .SelectMany(s => s.Items.OrderBy(i => i.ItemOrdenId).Select(i => (Item: i, Tienda: s.Vendedor?.NombreTienda, Vendedor: s.Vendedor)))
                .Where(x => x.Item.TipoProducto == TipoProducto.Patron)
                .ToList();
            if (patrones.Count == 0) return "";

            var html = new StringBuilder();
            html.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 14px;border:2px solid #111111;\">");
            html.Append("<tr><td style=\"padding:12px 14px;background:#111111;color:#ffffff;font-size:12px;font-weight:700;letter-spacing:0.08em;text-transform:uppercase;\">")
                .Append(patrones.Count > 1 ? "Tus patrones digitales" : "Tu patrón digital").Append("</td></tr>");

            foreach (var (item, tienda, vendedor) in patrones)
            {
                var archivo = EntregaPatron.Archivo(item);
                var url = IdentificadorMedia.UrlEntregaArchivo(archivo, urlMedia);
                html.Append("<tr><td style=\"padding:14px;border-top:1px solid #e6e6e6;font-size:14px;color:#222222;\">");
                html.Append("<strong>").Append(WebUtility.HtmlEncode(item.NombreProducto)).Append("</strong>");
                if (!string.IsNullOrWhiteSpace(tienda))
                    html.Append("<br><span style=\"font-size:12px;color:#6b6b6b;\">").Append(WebUtility.HtmlEncode(tienda)).Append("</span>");

                if (url != null)
                {
                    var etiqueta = EtiquetaBotonPatron(archivo!);
                    var urlHtml = WebUtility.HtmlEncode(url);
                    html.Append("<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:12px 0 0;\"><tr><td style=\"background:#111111;\">")
                        .Append("<a href=\"").Append(urlHtml)
                        .Append("\" style=\"display:inline-block;padding:11px 20px;color:#ffffff;text-decoration:none;font-size:13px;font-weight:700;letter-spacing:0.04em;\">")
                        .Append(etiqueta).Append("</a></td></tr></table>");
                    html.Append("<p style=\"margin:10px 0 0;font-size:12px;line-height:18px;color:#6b6b6b;\">Si el botón no funciona, copia este enlace en tu navegador:<br>")
                        .Append("<a href=\"").Append(urlHtml).Append("\" style=\"color:#222222;word-break:break-all;\">").Append(urlHtml).Append("</a></p>");
                }
                else
                {
                    html.Append("<p style=\"margin:10px 0 0;font-size:13px;line-height:19px;color:#6b6b6b;\">La tienda está preparando el archivo. Aparecerá en tu pedido en cuanto lo adjunte.");
                    var wa = EnlaceWhatsapp(vendedor?.NumeroWhatsapp,
                        $"Hola {vendedor?.NombreTienda}, compré el patrón \"{item.NombreProducto}\" (pedido {numeroOrden}) y aún no tengo el archivo.");
                    if (wa != null)
                        html.Append(" <a href=\"").Append(WebUtility.HtmlEncode(wa))
                            .Append("\" style=\"color:#222222;font-weight:700;\">Escríbele a la tienda por WhatsApp</a>");
                    html.Append("</p>");
                }
                html.Append("</td></tr>");
            }
            html.Append("</table>");
            return html.ToString();
        }

        private static string FilaTotal(string etiqueta, string valor, bool total)
        {
            var peso = total ? "700" : "400";
            var borde = total ? "border-top:1px solid #e6e6e6;" : "";
            return $"<tr><td colspan=\"2\" style=\"padding:{(total ? 14 : 8)}px 8px {(total ? 14 : 8)}px 12px;{borde}text-align:right;font-weight:{peso};\">{etiqueta}</td>" +
                   $"<td style=\"padding:{(total ? 14 : 8)}px 12px {(total ? 14 : 8)}px 0;{borde}text-align:right;font-weight:{peso};white-space:nowrap;\">{WebUtility.HtmlEncode(valor)}</td></tr>";
        }

        private static string Boton(string enlace) =>
            "<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" align=\"center\" style=\"margin:22px auto 0;\"><tr><td style=\"background:#111111;\">" +
            $"<a href=\"{WebUtility.HtmlEncode(enlace)}\" style=\"display:inline-block;padding:13px 26px;color:#ffffff;text-decoration:none;font-size:12px;font-weight:700;letter-spacing:0.12em;text-transform:uppercase;\">Ver mi pedido</a>" +
            "</td></tr></table>";
    }
}
