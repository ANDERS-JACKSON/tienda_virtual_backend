using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Modelo.SeguridadXqm;
using TiendaVirtual.Dominio.Servicios.Sistema;
using TiendaVirtual.Dominio.Servicios.SoporteXqm;
using TiendaVirtual.Dominio.Utilidad;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.SeguridadXqm;
using TiendaVirtual.Intercambio.Dto.Sistema;

namespace TiendaVirtual.Dominio.Servicios.SeguridadXqm.Implementacion
{
    public class UsuarioAdminServicio : IUsuarioAdminServicio
    {
        // Clave temporal (reseteo por admin): 12 caracteres sin ambiguos, vence en 24 h.
        private const int LONGITUD_CLAVE = 12;
        private static readonly string[] RolesPrivilegiados = { "ADMIN", "VERIFICADOR" };

        private readonly TiendaVirtualDbContext _context;
        private readonly ILogger<UsuarioAdminServicio> _logger;
        private readonly INotificacionServicio _notificacionServicio;
        private readonly IAuditoriaServicio _auditoria;
        private readonly IVerificacionReforzadaServicio _verificacion;
        private readonly IEmailServicio _email;

        public UsuarioAdminServicio(
            TiendaVirtualDbContext context,
            INotificacionServicio notificacionServicio,
            ILogger<UsuarioAdminServicio> logger,
            IAuditoriaServicio auditoria,
            IVerificacionReforzadaServicio verificacion,
            IEmailServicio email)
        {
            _logger = logger;
            _context = context;
            _notificacionServicio = notificacionServicio;
            _auditoria = auditoria;
            _verificacion = verificacion;
            _email = email;
        }

        private static bool EsPrivilegiado(string rol) =>
            RolesPrivilegiados.Contains(rol, StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Separación de funciones: una cuenta de tienda (VENDEDOR) nunca puede ser
        /// administradora de la plataforma (podría liquidarse pagos o moderarse a sí misma).
        /// </summary>
        private static string? ValidarSeparacionFunciones(IEnumerable<string> roles)
        {
            var set = roles.Select(r => r.ToUpperInvariant()).ToHashSet();
            if (set.Contains("VENDEDOR") && (set.Contains("ADMIN") || set.Contains("VERIFICADOR")))
                return "Una cuenta de tienda (VENDEDOR) no puede tener rol ADMIN ni VERIFICADOR. Usa una cuenta distinta.";
            return null;
        }

        /// <summary>Avisa por correo y en el panel a los demás administradores activos.</summary>
        private async Task AlertarAdministradoresAsync(Guid adminActualId, string titulo, string detalle)
        {
            try
            {
                var actor = await _context.Usuarios.AsNoTracking()
                    .Where(u => u.UsuarioId == adminActualId)
                    .Select(u => u.Correo)
                    .FirstOrDefaultAsync() ?? "desconocido";

                var admins = await _context.Usuarios.AsNoTracking()
                    .Where(u => u.Estado == TipoEstadoUsuario.Activo
                        && u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "ADMIN"))
                    .Select(u => new { u.UsuarioId, u.Correo })
                    .ToListAsync();

                var cuerpo = $"{detalle} Acción realizada por {actor} el {DateTime.UtcNow.AddHours(-5):dd/MM/yyyy HH:mm} (hora de Lima). " +
                             "Si no reconoces este cambio, revoca el acceso y cambia tus contraseñas de inmediato.";
                foreach (var a in admins)
                {
                    await _notificacionServicio.CrearAsync(a.UsuarioId, TipoNotificacion.SeguridadPrivilegios, titulo, cuerpo);
                    await _email.EnviarHtmlAsync(a.Correo, a.Correo, $"[Seguridad] {titulo}",
                        $"<p><strong>{System.Net.WebUtility.HtmlEncode(titulo)}</strong></p><p>{System.Net.WebUtility.HtmlEncode(cuerpo)}</p>");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No se pudo alertar a los administradores: {Titulo}", titulo);
            }
        }

        public async Task<ResultadoOperacion<PaginacionRespuestaDto<UsuarioAdminListadoDto>>> ListarAsync(
            string? busqueda, int? rolId, string? estado, int pagina, int tamanioPagina)
        {
            try
            {
                pagina = Math.Max(1, pagina);
                tamanioPagina = Math.Clamp(tamanioPagina, 1, 50);

                var query = _context.Usuarios.AsNoTracking()
                    .Include(u => u.Persona)
                    .Include(u => u.UsuarioRoles).ThenInclude(ur => ur.Rol)
                    .AsQueryable();

                if (!string.IsNullOrWhiteSpace(busqueda))
                {
                    var term = busqueda.Trim().ToLower();
                    query = query.Where(u =>
                        u.Correo.ToLower().Contains(term) ||
                        (u.Persona.Nombres + " " + u.Persona.ApellidoPaterno).ToLower().Contains(term) ||
                        u.Persona.NumeroDocumento.Contains(term));
                }

                if (rolId.HasValue)
                    query = query.Where(u => u.UsuarioRoles.Any(ur => ur.RolId == rolId.Value));

                if (!string.IsNullOrWhiteSpace(estado) && estado != "todos")
                {
                    var activo = estado.Equals("activo", StringComparison.OrdinalIgnoreCase);
                    query = activo
                        ? query.Where(u => u.Estado == TipoEstadoUsuario.Activo)
                        : query.Where(u => u.Estado != TipoEstadoUsuario.Activo);
                }

                var total = await query.CountAsync();
                var usuarios = await query
                    .OrderByDescending(u => u.FechaAlta)
                    .Skip((pagina - 1) * tamanioPagina)
                    .Take(tamanioPagina)
                    .ToListAsync();

                var items = usuarios.Select(MapearListado).ToList();

                return ResultadoOperacion<PaginacionRespuestaDto<UsuarioAdminListadoDto>>.SetExito(
                    new PaginacionRespuestaDto<UsuarioAdminListadoDto>
                    {
                        Items = items,
                        Pagina = pagina,
                        TamanioPagina = tamanioPagina,
                        TotalRegistros = total,
                        HayMas = pagina * tamanioPagina < total
                    });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en UsuarioAdminServicio.ListarAsync");
                return ResultadoOperacion<PaginacionRespuestaDto<UsuarioAdminListadoDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<UsuarioAdminDetalleDto>> ObtenerDetalleAsync(Guid usuarioId)
        {
            try
            {
                var u = await _context.Usuarios.AsNoTracking()
                    .Include(x => x.Persona)
                    .Include(x => x.UsuarioRoles).ThenInclude(ur => ur.Rol)
                    .Include(x => x.Vendedor)
                    .FirstOrDefaultAsync(x => x.UsuarioId == usuarioId);

                if (u == null)
                    return ResultadoOperacion<UsuarioAdminDetalleDto>.SetError("Usuario no encontrado.");

                var totalOrdenes = await _context.Ordenes.CountAsync(o => o.ClienteId == usuarioId);
                var totalGastado = await _context.Ordenes
                    .Where(o => o.ClienteId == usuarioId && o.Estado != TipoEstadoOrden.Cancelada)
                    .SumAsync(o => (decimal?)o.Total) ?? 0;

                var dto = MapearListado(u);
                var detalle = new UsuarioAdminDetalleDto
                {
                    UsuarioId = dto.UsuarioId,
                    Correo = dto.Correo,
                    NombreCompleto = dto.NombreCompleto,
                    DocumentoIdentidad = dto.DocumentoIdentidad,
                    Roles = dto.Roles,
                    Activo = dto.Activo,
                    FechaCreacion = dto.FechaCreacion,
                    UltimoAcceso = dto.UltimoAcceso,
                    Telefono = u.Persona.Telefono,
                    FechaNacimiento = u.Persona.FechaNacimiento?.ToDateTime(TimeOnly.MinValue),
                    VendedorId = u.Vendedor?.VendedorId,
                    NombreTienda = u.Vendedor?.NombreTienda,
                    TotalOrdenes = totalOrdenes,
                    TotalGastado = totalGastado,
                    Tiene2FA = u.TwoFactorEnabled && !string.IsNullOrEmpty(u.TwoFactorSecret)
                };

                return ResultadoOperacion<UsuarioAdminDetalleDto>.SetExito(detalle);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en UsuarioAdminServicio.ObtenerDetalleAsync");
                return ResultadoOperacion<UsuarioAdminDetalleDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<UsuarioAdminDetalleDto>> CrearAsync(CrearUsuarioAdminDto dto, Guid adminActualId)
        {
            try
            {
                if (dto == null)
                    return ResultadoOperacion<UsuarioAdminDetalleDto>.SetError("Datos requeridos.");

                var rolesSolicitados = (dto.Roles ?? new List<string>()).Select(r => r.Trim()).Where(r => r.Length > 0).ToList();
                var errorSod = ValidarSeparacionFunciones(rolesSolicitados);
                if (errorSod != null) return ResultadoOperacion<UsuarioAdminDetalleDto>.SetError(errorSod);

                var otorgaPrivilegio = rolesSolicitados.Any(EsPrivilegiado);
                if (otorgaPrivilegio)
                {
                    var errorStepUp = await _verificacion.VerificarAsync(adminActualId, dto.CodigoVerificacion);
                    if (errorStepUp != null) return ResultadoOperacion<UsuarioAdminDetalleDto>.SetError(errorStepUp);
                }

                var correo = dto.Correo?.Trim().ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(correo))
                    return ResultadoOperacion<UsuarioAdminDetalleDto>.SetError("El correo es obligatorio.");
                if (await _context.Usuarios.AnyAsync(u => u.Correo == correo))
                    return ResultadoOperacion<UsuarioAdminDetalleDto>.SetError("Ya existe una cuenta con este correo.");

                var clave = ContrasenaValidador.Validar(dto.Contrasena);
                if (!clave.Exito)
                    return ResultadoOperacion<UsuarioAdminDetalleDto>.SetError(clave.Mensaje);

                var nombres = dto.Nombres?.Trim();
                var apellido = dto.ApellidoPaterno?.Trim();
                if (string.IsNullOrWhiteSpace(nombres) || string.IsNullOrWhiteSpace(apellido))
                    return ResultadoOperacion<UsuarioAdminDetalleDto>.SetError("Nombres y apellido paterno son obligatorios.");

                TipoDocumentoIdentidad tipoDoc = TipoDocumentoIdentidad.DNI;
                if (dto.TipoDocumento != null && Enum.IsDefined(typeof(TipoDocumentoIdentidad), dto.TipoDocumento.Id))
                    tipoDoc = (TipoDocumentoIdentidad)dto.TipoDocumento.Id;

                var nroDoc = string.IsNullOrWhiteSpace(dto.NumeroDocumento) ? null : Persona.NormalizarDocumento(tipoDoc, dto.NumeroDocumento);
                if (!string.IsNullOrWhiteSpace(nroDoc))
                {
                    var existeDoc = await _context.Personas.AnyAsync(p =>
                        p.TipoDocumento == tipoDoc && p.NumeroDocumento == nroDoc);
                    if (existeDoc)
                        return ResultadoOperacion<UsuarioAdminDetalleDto>.SetError(
                            "Ya existe una persona registrada con este documento.");
                }

                var rolesPedidos = (dto.Roles ?? new List<string>())
                    .Select(r => r.Trim().ToUpperInvariant())
                    .Where(r => r.Length > 0)
                    .Distinct()
                    .ToList();
                if (rolesPedidos.Count == 0)
                    rolesPedidos.Add("CLIENTE");

                var nombresValidos = Enum.GetValues<TipoRol>().Select(r => r.GetDescription()).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (rolesPedidos.Any(r => !nombresValidos.Contains(r)))
                    return ResultadoOperacion<UsuarioAdminDetalleDto>.SetError(
                        "Roles válidos: ADMIN, CLIENTE, VENDEDOR, VERIFICADOR.");

                var rolesDb = await _context.Roles.AsNoTracking().ToListAsync();
                var rolIds = rolesDb
                    .Where(r => rolesPedidos.Contains(r.Nombre.ToUpperInvariant()))
                    .Select(r => r.RolId)
                    .ToList();
                if (rolIds.Count == 0)
                    return ResultadoOperacion<UsuarioAdminDetalleDto>.SetError("No se encontraron los roles indicados.");

                var persona = new Persona
                {
                    PersonaId = Guid.NewGuid(),
                    Nombres = nombres,
                    ApellidoPaterno = apellido,
                    ApellidoMaterno = string.IsNullOrWhiteSpace(dto.ApellidoMaterno) ? null : dto.ApellidoMaterno.Trim(),
                    Telefono = string.IsNullOrWhiteSpace(dto.Telefono) ? null : dto.Telefono.Trim(),
                    TipoDocumento = tipoDoc,
                    NumeroDocumento = nroDoc,
                    CorreoElectronico = correo
                };
                var validacionPersona = persona.Validar();
                if (!validacionPersona.Exito)
                    return ResultadoOperacion<UsuarioAdminDetalleDto>.SetError(validacionPersona.Mensaje);

                _context.Personas.Add(persona);
                await _context.SaveChangesAsync();

                var usuario = new Usuario
                {
                    UsuarioId = Guid.NewGuid(),
                    PersonaId = persona.PersonaId,
                    Correo = correo,
                    Contrasena = BCrypt.Net.BCrypt.HashPassword(dto.Contrasena),
                    CorreoConfirmado = true,
                    ForzarCambioClave = false,
                    Estado = dto.Activo ? TipoEstadoUsuario.Activo : TipoEstadoUsuario.Suspendido,
                    FechaAlta = DateTime.UtcNow,
                    FechaAceptacionTerminos = DateTime.UtcNow,
                    VersionPoliticas = PoliticasConsentimiento.VersionVigente
                };
                _context.Usuarios.Add(usuario);
                await _context.SaveChangesAsync();

                foreach (var rolId in rolIds)
                {
                    _context.UsuarioRoles.Add(new UsuarioRol
                    {
                        UsuarioId = usuario.UsuarioId,
                        RolId = rolId
                    });
                }
                await _context.SaveChangesAsync();
                await _auditoria.RegistrarAsync("usuario.crear", adminActualId, null,
                    $"{correo} roles={string.Join(",", rolesPedidos)}");

                if (otorgaPrivilegio)
                {
                    await AlertarAdministradoresAsync(adminActualId,
                        "Se creó una cuenta con privilegios",
                        $"Se creó la cuenta {correo} con rol {string.Join(", ", rolesPedidos.Where(EsPrivilegiado))}.");
                }

                return await ObtenerDetalleAsync(usuario.UsuarioId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en UsuarioAdminServicio.CrearAsync");
                return ResultadoOperacion<UsuarioAdminDetalleDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<bool>> ActivarAsync(Guid usuarioId, Guid adminActualId, string? codigoVerificacion)
        {
            try
            {
                var u = await _context.Usuarios
                    .Include(x => x.UsuarioRoles).ThenInclude(ur => ur.Rol)
                    .FirstOrDefaultAsync(x => x.UsuarioId == usuarioId);
                if (u == null) return ResultadoOperacion<bool>.SetError("Usuario no encontrado.");

                // Reactivar una cuenta con privilegios equivale a otorgarlos de nuevo.
                var privilegiado = u.UsuarioRoles.Any(ur => EsPrivilegiado(ur.Rol.Nombre));
                if (privilegiado)
                {
                    var errorStepUp = await _verificacion.VerificarAsync(adminActualId, codigoVerificacion);
                    if (errorStepUp != null) return ResultadoOperacion<bool>.SetError(errorStepUp);
                }

                u.Estado = TipoEstadoUsuario.Activo;
                await RevocarTokensRefrescoAsync(usuarioId);
                await _context.SaveChangesAsync();
                await _auditoria.RegistrarAsync("usuario.activar", adminActualId, null, $"usuario={usuarioId}");
                if (privilegiado)
                    await AlertarAdministradoresAsync(adminActualId, "Se reactivó una cuenta con privilegios",
                        $"Se reactivó la cuenta {u.Correo}.");
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en UsuarioAdminServicio.ActivarAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<bool>> DesactivarAsync(Guid usuarioId, Guid adminActualId)
        {
            using var trx = await _context.Database.BeginTransactionAsync();
            try
            {
                if (usuarioId == adminActualId)
                    return ResultadoOperacion<bool>.SetError("No puedes desactivar tu propia cuenta.");

                var u = await _context.Usuarios
                    .Include(x => x.UsuarioRoles).ThenInclude(ur => ur.Rol)
                    .FirstOrDefaultAsync(x => x.UsuarioId == usuarioId);
                if (u == null) return ResultadoOperacion<bool>.SetError("Usuario no encontrado.");

                if (u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "ADMIN"))
                {
                    var totalAdmins = await _context.UsuarioRoles
                        .CountAsync(ur => ur.Rol.Nombre == "ADMIN" &&
                            _context.Usuarios.Any(uu => uu.UsuarioId == ur.UsuarioId &&
                                uu.Estado == TipoEstadoUsuario.Activo));
                    if (totalAdmins <= 1)
                        return ResultadoOperacion<bool>.SetError("No se puede desactivar al último administrador activo.");
                }

                u.Estado = TipoEstadoUsuario.Suspendido;
                var tokens = await _context.TokensRefresco
                    .Where(t => t.UsuarioId == usuarioId && !t.Revocado)
                    .ToListAsync();
                foreach (var t in tokens) t.Revocado = true;

                await _context.SaveChangesAsync();
                await trx.CommitAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                await trx.RollbackAsync();
                _logger.LogError(ex, "Error en UsuarioAdminServicio.DesactivarAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<bool>> AsignarRolAsync(
            Guid usuarioId, int rolId, Guid adminActualId, string? codigoVerificacion)
        {
            try
            {
                var destino = await _context.Usuarios
                    .Include(u => u.UsuarioRoles).ThenInclude(ur => ur.Rol)
                    .FirstOrDefaultAsync(u => u.UsuarioId == usuarioId);
                if (destino == null)
                    return ResultadoOperacion<bool>.SetError("Usuario no encontrado.");
                var rol = await _context.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.RolId == rolId);
                if (rol == null)
                    return ResultadoOperacion<bool>.SetError("Rol no encontrado.");

                var existe = destino.UsuarioRoles.Any(ur => ur.RolId == (short)rolId);
                if (existe)
                    return ResultadoOperacion<bool>.SetExito(true);

                var rolesResultantes = destino.UsuarioRoles.Select(ur => ur.Rol.Nombre).Append(rol.Nombre);
                var errorSod = ValidarSeparacionFunciones(rolesResultantes);
                if (errorSod != null) return ResultadoOperacion<bool>.SetError(errorSod);

                var otorgaPrivilegio = EsPrivilegiado(rol.Nombre);
                if (otorgaPrivilegio)
                {
                    if (destino.Estado != TipoEstadoUsuario.Activo)
                        return ResultadoOperacion<bool>.SetError("Activa la cuenta antes de otorgarle privilegios.");
                    var errorStepUp = await _verificacion.VerificarAsync(adminActualId, codigoVerificacion);
                    if (errorStepUp != null) return ResultadoOperacion<bool>.SetError(errorStepUp);
                }

                _context.UsuarioRoles.Add(new UsuarioRol
                {
                    UsuarioId = usuarioId,
                    RolId = (short)rolId
                });

                // B3: al promover a ADMIN/VERIFICADOR hay que re-enrolar 2FA.
                if (otorgaPrivilegio)
                {
                    destino.TwoFactorEnabled = false;
                    destino.TwoFactorSecret = null;
                    destino.TotpUltimoPaso = null;
                }

                // B5: el refresh se corta ya; el JWT vigente se revalida contra la BD en cada request.
                await RevocarTokensRefrescoAsync(usuarioId);
                await _context.SaveChangesAsync();
                await _auditoria.RegistrarAsync("rol.asignar", adminActualId, null, $"usuario={usuarioId} rol={rol.Nombre}");
                if (otorgaPrivilegio)
                    await AlertarAdministradoresAsync(adminActualId, "Se otorgó un rol con privilegios",
                        $"Se otorgó el rol {rol.Nombre} a {destino.Correo}.");
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en UsuarioAdminServicio.AsignarRolAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<bool>> QuitarRolAsync(Guid usuarioId, int rolId, Guid adminActualId)
        {
            try
            {
                if (usuarioId == adminActualId && rolId == (int)TipoRol.Admin)
                    return ResultadoOperacion<bool>.SetError("No puedes quitarte el rol ADMIN a ti mismo.");

                var ur = await _context.UsuarioRoles
                    .FirstOrDefaultAsync(x => x.UsuarioId == usuarioId && x.RolId == (short)rolId);
                if (ur == null)
                    return ResultadoOperacion<bool>.SetExito(true);

                if (rolId == (int)TipoRol.Admin)
                {
                    // Solo cuentan los administradores ACTIVOS (uno suspendido no administra).
                    var totalAdmins = await _context.UsuarioRoles
                        .CountAsync(x => x.RolId == (short)TipoRol.Admin &&
                            _context.Usuarios.Any(u => u.UsuarioId == x.UsuarioId && u.Estado == TipoEstadoUsuario.Activo));
                    if (totalAdmins <= 1)
                        return ResultadoOperacion<bool>.SetError("Debe existir al menos un administrador activo.");
                }

                _context.UsuarioRoles.Remove(ur);
                await RevocarTokensRefrescoAsync(usuarioId);
                await _context.SaveChangesAsync();
                await _auditoria.RegistrarAsync("rol.quitar", adminActualId, null, $"usuario={usuarioId} rolId={rolId}");
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en UsuarioAdminServicio.QuitarRolAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<bool>> ResetearClaveAsync(
            Guid usuarioId, Guid adminActualId, string? codigoVerificacion)
        {
            try
            {
                if (usuarioId == adminActualId)
                    return ResultadoOperacion<bool>.SetError("Para tu propia cuenta usa \"Cambiar contraseña\".");

                var u = await _context.Usuarios
                    .Include(x => x.UsuarioRoles).ThenInclude(ur => ur.Rol)
                    .FirstOrDefaultAsync(x => x.UsuarioId == usuarioId);
                if (u == null) return ResultadoOperacion<bool>.SetError("Usuario no encontrado.");

                // Resetear la clave de un admin/verificador es tomar control de su cuenta.
                var privilegiado = u.UsuarioRoles.Any(ur => EsPrivilegiado(ur.Rol.Nombre));
                if (privilegiado)
                {
                    var errorStepUp = await _verificacion.VerificarAsync(adminActualId, codigoVerificacion);
                    if (errorStepUp != null) return ResultadoOperacion<bool>.SetError(errorStepUp);
                }

                var clave = GenerarClaveAleatoria(LONGITUD_CLAVE);
                u.Contrasena = BCrypt.Net.BCrypt.HashPassword(clave);
                u.ForzarCambioClave = true;
                // C2: la clave temporal vence a las 24h.
                u.ClaveTemporalExpira = DateTime.UtcNow.AddHours(24);
                u.IntentosFallidosAcceso = 0;
                u.BloqueadoHasta = null;

                // M9: un reseteo de contraseña invalida las sesiones abiertas.
                var tokens = await _context.TokensRefresco
                    .Where(t => t.UsuarioId == usuarioId && !t.Revocado)
                    .ToListAsync();
                foreach (var token in tokens)
                    token.Revocado = true;

                await _context.SaveChangesAsync();
                await _auditoria.RegistrarAsync("usuario.resetear_clave", adminActualId, null, $"usuario={usuarioId}");
                if (privilegiado)
                    await AlertarAdministradoresAsync(adminActualId, "Se restableció la clave de una cuenta con privilegios",
                        $"Se restableció la contraseña de {u.Correo}.");

                await _notificacionServicio.CrearAsync(
                    usuarioId,
                    TipoNotificacion.CreacionUsuario,
                    "Contraseña restablecida",
                    "Un administrador restableció tu contraseña. Revisa tu correo.",
                    null,
                    plantillaEmail: PlantillaCorreo.CreacionUsuario,
                    placeholdersEmail: new Dictionary<string, string>
                    {
                        ["usuario"] = u.Correo,
                        ["clave"] = clave
                    });

                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en UsuarioAdminServicio.ResetearClaveAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<List<RolDto>>> ListarRolesAsync()
        {
            try
            {
                var roles = await _context.Roles.AsNoTracking()
                    .OrderBy(r => r.RolId)
                    .Select(r => new RolDto { RolId = r.RolId, Nombre = r.Nombre })
                    .ToListAsync();
                return ResultadoOperacion<List<RolDto>>.SetExito(roles);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en UsuarioAdminServicio.ListarRolesAsync");
                return ResultadoOperacion<List<RolDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        private static UsuarioAdminListadoDto MapearListado(Usuario u) => new()
        {
            UsuarioId = u.UsuarioId,
            Correo = u.Correo,
            NombreCompleto = $"{u.Persona.Nombres} {u.Persona.ApellidoPaterno}".Trim(),
            DocumentoIdentidad = u.Persona.NumeroDocumento,
            Roles = u.UsuarioRoles.Select(ur => ur.Rol.Nombre).ToList(),
            Activo = u.Estado == TipoEstadoUsuario.Activo,
            FechaCreacion = u.FechaAlta,
            UltimoAcceso = u.UltimoAcceso
        };

        private async Task RevocarTokensRefrescoAsync(Guid usuarioId)
        {
            var tokens = await _context.TokensRefresco
                .Where(t => t.UsuarioId == usuarioId && !t.Revocado)
                .ToListAsync();
            foreach (var t in tokens)
                t.Revocado = true;
        }

        /// <summary>
        /// Clave temporal criptográficamente aleatoria, sin sesgo de módulo y con
        /// mayúscula, minúscula, número y símbolo (cumple la política de contraseñas).
        /// </summary>
        private static string GenerarClaveAleatoria(int longitud)
        {
            const string mayus = "ABCDEFGHJKLMNPQRSTUVWXYZ";
            const string minus = "abcdefghijkmnpqrstuvwxyz";
            const string digitos = "23456789";
            const string simbolos = "!@#$%*?";
            var todos = mayus + minus + digitos + simbolos;
            if (longitud < 12) longitud = 12;

            var chars = new List<char>
            {
                mayus[System.Security.Cryptography.RandomNumberGenerator.GetInt32(mayus.Length)],
                minus[System.Security.Cryptography.RandomNumberGenerator.GetInt32(minus.Length)],
                digitos[System.Security.Cryptography.RandomNumberGenerator.GetInt32(digitos.Length)],
                simbolos[System.Security.Cryptography.RandomNumberGenerator.GetInt32(simbolos.Length)],
            };
            while (chars.Count < longitud)
                chars.Add(todos[System.Security.Cryptography.RandomNumberGenerator.GetInt32(todos.Length)]);

            // Mezcla Fisher-Yates para que los obligatorios no queden al inicio.
            for (var i = chars.Count - 1; i > 0; i--)
            {
                var j = System.Security.Cryptography.RandomNumberGenerator.GetInt32(i + 1);
                (chars[i], chars[j]) = (chars[j], chars[i]);
            }
            return new string(chars.ToArray());
        }
    }
}
