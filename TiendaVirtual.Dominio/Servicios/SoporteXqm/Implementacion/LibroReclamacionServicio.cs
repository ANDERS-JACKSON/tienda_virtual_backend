using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Modelo.SoporteXqm;
using TiendaVirtual.Dominio.Servicios.Sistema;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.Sistema;
using TiendaVirtual.Intercambio.Dto.SoporteXqm;

namespace TiendaVirtual.Dominio.Servicios.SoporteXqm.Implementacion
{
    /// <summary>
    /// Libro de Reclamaciones virtual (Código de Protección y Defensa del Consumidor).
    /// En la multitienda la plataforma es el proveedor que responde; la tienda
    /// involucrada (si el pedido se identifica) puede ver la hoja en solo lectura.
    /// </summary>
    public class LibroReclamacionServicio : ILibroReclamacionServicio
    {
        private static readonly HashSet<string> Tipos = new(StringComparer.OrdinalIgnoreCase) { "reclamo", "queja" };
        private static readonly HashSet<string> Bienes = new(StringComparer.OrdinalIgnoreCase) { "producto", "servicio" };
        private static readonly HashSet<string> Documentos = new(StringComparer.OrdinalIgnoreCase) { "DNI", "CE", "PASAPORTE", "RUC" };
        private const int PlazoDiasHabiles = 15;
        private const int AvisoPorVencerDias = 3;

        private readonly TiendaVirtualDbContext _context;
        private readonly IEmailServicio _email;
        private readonly IAuditoriaServicio _auditoria;
        private readonly ILogger<LibroReclamacionServicio> _logger;

        public LibroReclamacionServicio(
            TiendaVirtualDbContext context,
            IEmailServicio email,
            IAuditoriaServicio auditoria,
            ILogger<LibroReclamacionServicio> logger)
        {
            _context = context;
            _email = email;
            _auditoria = auditoria;
            _logger = logger;
        }

        // ─────────────────────────────────────────────────────
        // Registro público (sin cuenta)
        // ─────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<ConstanciaLibroDto>> RegistrarAsync(
            RegistrarLibroReclamacionDto dto, string? direccionIp = null)
        {
            var error = Validar(dto);
            if (error != null) return ResultadoOperacion<ConstanciaLibroDto>.SetError(error);

            try
            {
                var ahora = DateTime.UtcNow;
                var numeroOrden = string.IsNullOrWhiteSpace(dto.NumeroOrden) ? null : dto.NumeroOrden.Trim().ToUpperInvariant();
                var hoja = new LibroReclamacion
                {
                    LibroReclamacionId = Guid.NewGuid(),
                    Tipo = dto.Tipo.Trim().ToLowerInvariant(),
                    NombreConsumidor = dto.NombreConsumidor.Trim(),
                    TipoDocumento = dto.TipoDocumento.Trim().ToUpperInvariant(),
                    NumeroDocumento = dto.NumeroDocumento.Trim(),
                    Domicilio = dto.Domicilio.Trim(),
                    Correo = dto.Correo.Trim().ToLowerInvariant(),
                    Telefono = string.IsNullOrWhiteSpace(dto.Telefono) ? null : dto.Telefono.Trim(),
                    EsMenorDeEdad = dto.EsMenorDeEdad,
                    NombreApoderado = dto.EsMenorDeEdad ? dto.NombreApoderado?.Trim() : null,
                    BienContratado = dto.BienContratado.Trim().ToLowerInvariant(),
                    DescripcionBien = dto.DescripcionBien.Trim(),
                    MontoReclamado = dto.MontoReclamado is > 0 ? Math.Round(dto.MontoReclamado.Value, 2) : null,
                    NumeroOrden = numeroOrden,
                    Detalle = dto.Detalle.Trim(),
                    PedidoConsumidor = dto.PedidoConsumidor.Trim(),
                    Estado = "pendiente",
                    Fecha = ahora,
                    FechaLimiteRespuesta = SumarDiasHabiles(ahora, PlazoDiasHabiles),
                    DireccionIp = direccionIp?.Length > 45 ? direccionIp[..45] : direccionIp,
                };

                // Vincula con el pedido (número de orden o de la parte de una tienda).
                if (numeroOrden != null)
                {
                    var sub = await _context.Subordenes.AsNoTracking()
                        .Where(s => s.NumeroSuborden == numeroOrden)
                        .Select(s => new { s.OrdenId, s.VendedorId })
                        .FirstOrDefaultAsync();
                    if (sub != null)
                    {
                        hoja.OrdenId = sub.OrdenId;
                        hoja.VendedorId = sub.VendedorId;
                    }
                    else
                    {
                        var orden = await _context.Ordenes.AsNoTracking()
                            .Where(o => o.NumeroOrden == numeroOrden)
                            .Select(o => new { o.OrdenId, Vendedores = o.Subordenes.Select(s => s.VendedorId).Distinct().ToList() })
                            .FirstOrDefaultAsync();
                        if (orden != null)
                        {
                            hoja.OrdenId = orden.OrdenId;
                            if (orden.Vendedores.Count == 1) hoja.VendedorId = orden.Vendedores[0];
                        }
                    }
                }

                // Numeración correlativa sin carreras: candado transaccional de Postgres.
                await using (var tx = await _context.Database.BeginTransactionAsync())
                {
                    await _context.Database.ExecuteSqlRawAsync(
                        "SELECT pg_advisory_xact_lock(hashtext('xqm_soporte.libro_reclamacion.numero'))");
                    var prefijo = $"LR-{ahora.Year}-";
                    var ultimo = await _context.LibrosReclamacion
                        .Where(x => x.Numero.StartsWith(prefijo))
                        .OrderByDescending(x => x.Numero)
                        .Select(x => x.Numero)
                        .FirstOrDefaultAsync();
                    var siguiente = 1;
                    if (ultimo != null && int.TryParse(ultimo[prefijo.Length..], out var n)) siguiente = n + 1;
                    hoja.Numero = prefijo + siguiente.ToString("D6");

                    _context.LibrosReclamacion.Add(hoja);
                    await _context.SaveChangesAsync();
                    await tx.CommitAsync();
                }

                var enviada = await _email.EnviarHtmlAsync(
                    hoja.Correo,
                    hoja.NombreConsumidor,
                    $"Constancia de tu {hoja.Tipo} {hoja.Numero}",
                    HtmlConstancia(hoja));
                if (enviada)
                {
                    hoja.ConstanciaEnviadaEn = DateTime.UtcNow;
                    await _context.SaveChangesAsync();
                }

                return ResultadoOperacion<ConstanciaLibroDto>.SetExito(new ConstanciaLibroDto
                {
                    Numero = hoja.Numero,
                    Fecha = hoja.Fecha,
                    FechaLimiteRespuesta = hoja.FechaLimiteRespuesta,
                    ConstanciaEnviada = enviada,
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en LibroReclamacionServicio.RegistrarAsync");
                return ResultadoOperacion<ConstanciaLibroDto>.SetError("No pudimos registrar tu hoja. Intenta nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────
        // Administración
        // ─────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<PaginacionRespuestaDto<LibroReclamacionListadoDto>>> ListarAdminAsync(
            string? busqueda, string? estado, string? tipo, bool soloVencidos, int pagina, int tamanioPagina)
        {
            try
            {
                var query = _context.LibrosReclamacion.AsNoTracking().AsQueryable();
                query = AplicarFiltros(query, busqueda, estado, tipo, soloVencidos);
                return ResultadoOperacion<PaginacionRespuestaDto<LibroReclamacionListadoDto>>.SetExito(
                    await PaginarAsync(query, pagina, tamanioPagina));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en LibroReclamacionServicio.ListarAdminAsync");
                return ResultadoOperacion<PaginacionRespuestaDto<LibroReclamacionListadoDto>>.SetError(
                    "Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<LibroReclamacionResumenDto>> ResumenAdminAsync()
        {
            try
            {
                var ahora = DateTime.UtcNow;
                var limiteAviso = ahora.AddDays(AvisoPorVencerDias);
                var q = _context.LibrosReclamacion.AsNoTracking();
                var resumen = new LibroReclamacionResumenDto
                {
                    Total = await q.CountAsync(),
                    Pendientes = await q.CountAsync(x => x.Estado == "pendiente"),
                    Vencidos = await q.CountAsync(x => x.Estado == "pendiente" && x.FechaLimiteRespuesta < ahora),
                    PorVencer = await q.CountAsync(x => x.Estado == "pendiente"
                        && x.FechaLimiteRespuesta >= ahora && x.FechaLimiteRespuesta <= limiteAviso),
                    Respondidos = await q.CountAsync(x => x.Estado == "respondido"),
                };
                return ResultadoOperacion<LibroReclamacionResumenDto>.SetExito(resumen);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en LibroReclamacionServicio.ResumenAdminAsync");
                return ResultadoOperacion<LibroReclamacionResumenDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<LibroReclamacionDetalleDto>> ObtenerDetalleAdminAsync(Guid id)
        {
            try
            {
                var hoja = await _context.LibrosReclamacion.AsNoTracking().FirstOrDefaultAsync(x => x.LibroReclamacionId == id);
                if (hoja == null) return ResultadoOperacion<LibroReclamacionDetalleDto>.SetError("Hoja no encontrada.");
                return ResultadoOperacion<LibroReclamacionDetalleDto>.SetExito(await MapearDetalleAsync(hoja));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en LibroReclamacionServicio.ObtenerDetalleAdminAsync");
                return ResultadoOperacion<LibroReclamacionDetalleDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<LibroReclamacionDetalleDto>> ResponderAsync(
            Guid id, Guid adminId, ResponderLibroReclamacionDto dto)
        {
            try
            {
                var respuesta = dto?.Respuesta?.Trim() ?? string.Empty;
                if (respuesta.Length < 20)
                    return ResultadoOperacion<LibroReclamacionDetalleDto>.SetError("La respuesta debe tener al menos 20 caracteres.");
                if (respuesta.Length > 5000)
                    return ResultadoOperacion<LibroReclamacionDetalleDto>.SetError("La respuesta no puede superar los 5000 caracteres.");

                var hoja = await _context.LibrosReclamacion.FirstOrDefaultAsync(x => x.LibroReclamacionId == id);
                if (hoja == null) return ResultadoOperacion<LibroReclamacionDetalleDto>.SetError("Hoja no encontrada.");
                if (hoja.Estado == "respondido")
                    return ResultadoOperacion<LibroReclamacionDetalleDto>.SetError(
                        "Esta hoja ya fue respondida; la respuesta registrada no se puede modificar.");

                hoja.Respuesta = respuesta;
                hoja.FechaRespuesta = DateTime.UtcNow;
                hoja.RespondidoPor = adminId;
                hoja.Estado = "respondido";
                await _context.SaveChangesAsync();
                await _auditoria.RegistrarAsync("libro_reclamacion.responder", adminId, null, hoja.Numero);

                var enviada = await _email.EnviarHtmlAsync(
                    hoja.Correo,
                    hoja.NombreConsumidor,
                    $"Respuesta a tu {hoja.Tipo} {hoja.Numero}",
                    HtmlRespuesta(hoja));
                if (enviada)
                {
                    hoja.RespuestaEnviadaEn = DateTime.UtcNow;
                    await _context.SaveChangesAsync();
                }

                return ResultadoOperacion<LibroReclamacionDetalleDto>.SetExito(
                    await MapearDetalleAsync(hoja),
                    enviada
                        ? "Respuesta registrada y enviada al correo del consumidor."
                        : "Respuesta registrada, pero el correo no se pudo enviar. Revisa la configuración de correo.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en LibroReclamacionServicio.ResponderAsync");
                return ResultadoOperacion<LibroReclamacionDetalleDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────
        // Vendedor (solo lectura de su tienda)
        // ─────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<PaginacionRespuestaDto<LibroReclamacionListadoDto>>> ListarVendedorAsync(
            Guid usuarioVendedorId, string? estado, int pagina, int tamanioPagina)
        {
            try
            {
                var vendedorId = await ObtenerVendedorIdAsync(usuarioVendedorId);
                if (vendedorId == null)
                    return ResultadoOperacion<PaginacionRespuestaDto<LibroReclamacionListadoDto>>.SetError("No tienes un perfil de vendedor.");

                var query = _context.LibrosReclamacion.AsNoTracking().Where(x => x.VendedorId == vendedorId);
                query = AplicarFiltros(query, null, estado, null, false);
                return ResultadoOperacion<PaginacionRespuestaDto<LibroReclamacionListadoDto>>.SetExito(
                    await PaginarAsync(query, pagina, tamanioPagina));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en LibroReclamacionServicio.ListarVendedorAsync");
                return ResultadoOperacion<PaginacionRespuestaDto<LibroReclamacionListadoDto>>.SetError(
                    "Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<LibroReclamacionDetalleDto>> ObtenerDetalleVendedorAsync(Guid usuarioVendedorId, Guid id)
        {
            try
            {
                var vendedorId = await ObtenerVendedorIdAsync(usuarioVendedorId);
                if (vendedorId == null)
                    return ResultadoOperacion<LibroReclamacionDetalleDto>.SetError("No tienes un perfil de vendedor.");

                var hoja = await _context.LibrosReclamacion.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.LibroReclamacionId == id && x.VendedorId == vendedorId);
                if (hoja == null) return ResultadoOperacion<LibroReclamacionDetalleDto>.SetError("Hoja no encontrada.");

                var detalle = await MapearDetalleAsync(hoja);
                // Datos personales mínimos para la tienda (Ley 29733): sin domicilio ni documento.
                detalle.Domicilio = "—";
                detalle.NumeroDocumento = Enmascarar(detalle.NumeroDocumento);
                detalle.Telefono = null;
                detalle.RespondidoPorNombre = null;
                return ResultadoOperacion<LibroReclamacionDetalleDto>.SetExito(detalle);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en LibroReclamacionServicio.ObtenerDetalleVendedorAsync");
                return ResultadoOperacion<LibroReclamacionDetalleDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────
        // Helpers
        // ─────────────────────────────────────────────────────
        private static IQueryable<LibroReclamacion> AplicarFiltros(
            IQueryable<LibroReclamacion> query, string? busqueda, string? estado, string? tipo, bool soloVencidos)
        {
            if (!string.IsNullOrWhiteSpace(busqueda))
            {
                var q = busqueda.Trim().ToLower();
                query = query.Where(x =>
                    x.Numero.ToLower().Contains(q) ||
                    x.NombreConsumidor.ToLower().Contains(q) ||
                    x.Correo.ToLower().Contains(q) ||
                    x.NumeroDocumento.Contains(q) ||
                    (x.NumeroOrden != null && x.NumeroOrden.ToLower().Contains(q)));
            }
            if (!string.IsNullOrWhiteSpace(estado) && estado != "todos")
                query = query.Where(x => x.Estado == estado.Trim().ToLower());
            if (!string.IsNullOrWhiteSpace(tipo) && tipo != "todos")
                query = query.Where(x => x.Tipo == tipo.Trim().ToLower());
            if (soloVencidos)
            {
                var ahora = DateTime.UtcNow;
                query = query.Where(x => x.Estado == "pendiente" && x.FechaLimiteRespuesta < ahora);
            }
            return query;
        }

        private async Task<PaginacionRespuestaDto<LibroReclamacionListadoDto>> PaginarAsync(
            IQueryable<LibroReclamacion> query, int pagina, int tamanioPagina)
        {
            pagina = Math.Max(1, pagina);
            tamanioPagina = Math.Clamp(tamanioPagina, 1, 100);
            var total = await query.CountAsync();
            var filas = await query
                // Primero lo pendiente con plazo más próximo; luego lo más reciente.
                .OrderBy(x => x.Estado == "pendiente" ? 0 : 1)
                .ThenBy(x => x.Estado == "pendiente" ? x.FechaLimiteRespuesta : DateTime.MaxValue)
                .ThenByDescending(x => x.Fecha)
                .Skip((pagina - 1) * tamanioPagina)
                .Take(tamanioPagina)
                .ToListAsync();

            var tiendas = await NombresTiendasAsync(filas.Select(f => f.VendedorId));
            var ahora = DateTime.UtcNow;
            return new PaginacionRespuestaDto<LibroReclamacionListadoDto>
            {
                Items = filas.Select(f => MapearListado(f, tiendas, ahora)).ToList(),
                Pagina = pagina,
                TamanioPagina = tamanioPagina,
                TotalRegistros = total,
                HayMas = pagina * tamanioPagina < total,
            };
        }

        private async Task<Dictionary<int, string>> NombresTiendasAsync(IEnumerable<int?> ids)
        {
            var lista = ids.Where(i => i.HasValue).Select(i => i!.Value).Distinct().ToList();
            if (lista.Count == 0) return new Dictionary<int, string>();
            return await _context.Vendedores.AsNoTracking()
                .Where(v => lista.Contains(v.VendedorId))
                .ToDictionaryAsync(v => v.VendedorId, v => v.NombreTienda);
        }

        private static LibroReclamacionListadoDto MapearListado(
            LibroReclamacion x, IReadOnlyDictionary<int, string> tiendas, DateTime ahora)
        {
            var dto = new LibroReclamacionListadoDto();
            CopiarListado(x, dto, tiendas, ahora);
            return dto;
        }

        private static void CopiarListado(
            LibroReclamacion x, LibroReclamacionListadoDto dto, IReadOnlyDictionary<int, string> tiendas, DateTime ahora)
        {
            dto.LibroReclamacionId = x.LibroReclamacionId;
            dto.Numero = x.Numero;
            dto.Tipo = x.Tipo;
            dto.NombreConsumidor = x.NombreConsumidor;
            dto.Correo = x.Correo;
            dto.Estado = x.Estado;
            dto.Fecha = x.Fecha;
            dto.FechaLimiteRespuesta = x.FechaLimiteRespuesta;
            dto.Vencido = x.Estado == "pendiente" && x.FechaLimiteRespuesta < ahora;
            dto.DiasRestantes = x.Estado == "pendiente"
                ? (int)Math.Ceiling((x.FechaLimiteRespuesta - ahora).TotalDays)
                : 0;
            dto.NumeroOrden = x.NumeroOrden;
            dto.NombreTienda = x.VendedorId.HasValue && tiendas.TryGetValue(x.VendedorId.Value, out var t) ? t : null;
            dto.MontoReclamado = x.MontoReclamado;
            dto.FechaRespuesta = x.FechaRespuesta;
        }

        private async Task<LibroReclamacionDetalleDto> MapearDetalleAsync(LibroReclamacion x)
        {
            var tiendas = await NombresTiendasAsync(new[] { x.VendedorId });
            string? respondidoPor = null;
            if (x.RespondidoPor.HasValue)
            {
                respondidoPor = await _context.Usuarios.AsNoTracking()
                    .Where(u => u.UsuarioId == x.RespondidoPor.Value)
                    .Select(u => (u.Persona.Nombres + " " + (u.Persona.ApellidoPaterno ?? "")).Trim())
                    .FirstOrDefaultAsync();
            }

            var dto = new LibroReclamacionDetalleDto
            {
                TipoDocumento = x.TipoDocumento,
                NumeroDocumento = x.NumeroDocumento,
                Domicilio = x.Domicilio,
                Telefono = x.Telefono,
                EsMenorDeEdad = x.EsMenorDeEdad,
                NombreApoderado = x.NombreApoderado,
                BienContratado = x.BienContratado,
                DescripcionBien = x.DescripcionBien,
                Detalle = x.Detalle,
                PedidoConsumidor = x.PedidoConsumidor,
                ConstanciaEnviadaEn = x.ConstanciaEnviadaEn,
                Respuesta = x.Respuesta,
                RespondidoPorNombre = respondidoPor,
                RespuestaEnviadaEn = x.RespuestaEnviadaEn,
                OrdenId = x.OrdenId,
                VendedorId = x.VendedorId,
            };
            CopiarListado(x, dto, tiendas, DateTime.UtcNow);
            return dto;
        }

        private async Task<int?> ObtenerVendedorIdAsync(Guid usuarioId) =>
            await _context.Vendedores.AsNoTracking()
                .Where(v => v.UsuarioId == usuarioId)
                .Select(v => (int?)v.VendedorId)
                .FirstOrDefaultAsync();

        private static string Enmascarar(string valor) =>
            string.IsNullOrEmpty(valor) || valor.Length <= 3
                ? "***"
                : new string('*', valor.Length - 3) + valor[^3..];

        private static string E(string? valor) => WebUtility.HtmlEncode(valor ?? string.Empty);

        private static string Parrafos(string texto) =>
            string.Join("", texto.Replace("\r\n", "\n").Split('\n')
                .Select(l => $"<p style=\"margin:0 0 8px\">{E(l)}</p>"));

        private static string HtmlConstancia(LibroReclamacion h) =>
            $"<p>Hola {E(h.NombreConsumidor)},</p>" +
            $"<p>Registramos tu <strong>{E(h.Tipo)}</strong> con el número <strong>{E(h.Numero)}</strong> " +
            $"el {h.Fecha.AddHours(-5):dd/MM/yyyy HH:mm} (hora de Lima).</p>" +
            $"<p><strong>Bien contratado:</strong> {E(h.BienContratado)} — {E(h.DescripcionBien)}</p>" +
            "<p><strong>Detalle:</strong></p>" + Parrafos(h.Detalle) +
            "<p><strong>Pedido del consumidor:</strong></p>" + Parrafos(h.PedidoConsumidor) +
            $"<p>Te responderemos a más tardar el <strong>{h.FechaLimiteRespuesta.AddHours(-5):dd/MM/yyyy}</strong>.</p>" +
            "<p style=\"color:#666;font-size:12px\">La formulación del reclamo no impide acudir a otras vías de solución de " +
            "controversias ni es requisito previo para interponer una denuncia ante el INDECOPI.</p>";

        private static string HtmlRespuesta(LibroReclamacion h) =>
            $"<p>Hola {E(h.NombreConsumidor)},</p>" +
            $"<p>Esta es nuestra respuesta a tu {E(h.Tipo)} <strong>{E(h.Numero)}</strong>:</p>" +
            Parrafos(h.Respuesta ?? string.Empty) +
            $"<p style=\"color:#666;font-size:12px\">Fecha de respuesta: {h.FechaRespuesta?.AddHours(-5):dd/MM/yyyy HH:mm} (hora de Lima).</p>";

        private static string? Validar(RegistrarLibroReclamacionDto dto)
        {
            if (dto == null) return "Completa el formulario.";
            if (!dto.Acepta) return "Confirma que los datos son correctos.";
            if (!Tipos.Contains(dto.Tipo?.Trim() ?? "")) return "Elige reclamo o queja.";
            if (!Bienes.Contains(dto.BienContratado?.Trim() ?? "")) return "Elige producto o servicio.";
            var tipoDoc = dto.TipoDocumento?.Trim().ToUpperInvariant() ?? "";
            if (!Documentos.Contains(tipoDoc)) return "El tipo de documento no es válido.";
            var numero = dto.NumeroDocumento?.Trim() ?? "";
            var doc = tipoDoc switch
            {
                "DNI" when numero.Length != 8 || !numero.All(char.IsDigit) => "El DNI debe tener 8 dígitos.",
                "RUC" when numero.Length != 11 || !numero.All(char.IsDigit) => "El RUC debe tener 11 dígitos.",
                "CE" when numero.Length < 9 || numero.Length > 12 || !numero.All(char.IsLetterOrDigit) => "El carné de extranjería no es válido.",
                "PASAPORTE" when numero.Length < 6 || numero.Length > 12 || !numero.All(char.IsLetterOrDigit) => "El pasaporte no es válido.",
                _ => null,
            };
            if (doc != null) return doc;
            var tel = dto.Telefono?.Trim();
            if (!string.IsNullOrEmpty(tel) && (tel.Length != 9 || !tel.All(char.IsDigit)))
                return "El teléfono debe tener 9 dígitos.";
            if (dto.EsMenorDeEdad && string.IsNullOrWhiteSpace(dto.NombreApoderado))
                return "Si eres menor de edad, indica el nombre de tu padre, madre o apoderado.";
            if (dto.MontoReclamado is < 0 or > 1_000_000)
                return "El monto reclamado no es válido.";
            if (string.IsNullOrWhiteSpace(dto.NombreConsumidor)
                || string.IsNullOrWhiteSpace(dto.Domicilio)
                || string.IsNullOrWhiteSpace(dto.Correo)
                || string.IsNullOrWhiteSpace(dto.DescripcionBien)
                || string.IsNullOrWhiteSpace(dto.Detalle)
                || string.IsNullOrWhiteSpace(dto.PedidoConsumidor))
                return "Completa los campos obligatorios.";
            if (dto.Detalle.Trim().Length < 10 || dto.PedidoConsumidor.Trim().Length < 5)
                return "Describe con más detalle el reclamo y lo que solicitas.";
            return null;
        }

        private static DateTime SumarDiasHabiles(DateTime inicio, int dias)
        {
            var fecha = inicio;
            var agregados = 0;
            while (agregados < dias)
            {
                fecha = fecha.AddDays(1);
                if (fecha.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday)
                    agregados++;
            }
            return fecha;
        }
    }
}
