using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Extensiones.SeguridadXqm;
using TiendaVirtual.Dominio.Modelo.PagoXqm;
using TiendaVirtual.Dominio.Modelo.SeguridadXqm;
using TiendaVirtual.Dominio.Modelo.VendedorXqm;
using TiendaVirtual.Dominio.Servicios.Sistema;
using TiendaVirtual.Dominio.Servicios.Sistema.Implementacion;
using TiendaVirtual.Dominio.Servicios.SoporteXqm;
using TiendaVirtual.Dominio.Utilidad;
using EmailTransaccional = TiendaVirtual.Dominio.Servicios.SoporteXqm.IEmailServicio;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.SeguridadXqm;

namespace TiendaVirtual.Dominio.Servicios.SeguridadXqm.Implementacion
{
    public partial class AutenticacionServicio : IAutenticacionServicio
    {
        protected readonly TiendaVirtualDbContext _context;
        private readonly ILogger<AutenticacionServicio> _logger;
        protected readonly JwtTokenService _jwtService;
        protected readonly ITwoFactorService _twoFactorService;
        private readonly IAuditoriaServicio _auditoria;
        protected readonly IConfiguration _configuration;
        protected readonly INotificacionServicio _notificacionServicio;
        protected readonly IGoogleAuthServicio _googleAuth;
        protected readonly EmailTransaccional _email;

        private const int DURACION_TOKEN_MINUTOS = 60;
        private const int DURACION_REFRESH_DIAS = 30;
        private const int DURACION_REFRESH_INVITADO_DIAS = 1;
        private const int LONGITUD_CLAVE_AUTO = 6;

        // A4+M12 / C2: intentos fallidos antes de bloquear login o
        // establecer-contrasena-inicial, y minutos de bloqueo.
        private const int MAX_INTENTOS_ACCESO = 5;
        private const int BLOQUEO_ACCESO_MINUTOS = 15;

        // C2: vigencia de la clave temporal de 6 dígitos (registro / reseteo admin).
        private const int CLAVE_TEMPORAL_HORAS = 24;

        // A3: intentos fallidos antes de bloquear la verificación de 2FA.
        private const int MAX_INTENTOS_2FA = 5;
        private const int BLOQUEO_2FA_MINUTOS = 15;

        // M10: hash BCrypt "de relleno" para equiparar el tiempo de respuesta cuando
        // el correo no existe (evita que el tiempo de respuesta delate si una cuenta existe).
        private static readonly string HashDummyBCrypt =
            BCrypt.Net.BCrypt.HashPassword("valor-de-relleno-no-es-una-clave-real");

        // Roles que exigen 2FA obligatorio
        private static readonly string[] ROLES_CON_2FA = { "ADMIN", "VERIFICADOR" };

        public AutenticacionServicio(TiendaVirtualDbContext context,
            JwtTokenService jwtService,
            ITwoFactorService twoFactorService,
            IConfiguration configuration,
            INotificacionServicio notificacionServicio,
            IGoogleAuthServicio googleAuth,
            EmailTransaccional email,
            ILogger<AutenticacionServicio> logger,
            IAuditoriaServicio auditoria)
        {
            _logger = logger;
            _context = context;
            _jwtService = jwtService;
            _twoFactorService = twoFactorService;
            _configuration = configuration;
            _notificacionServicio = notificacionServicio;
            _googleAuth = googleAuth;
            _email = email;
            _auditoria = auditoria;
        }

        // LOGIN (paso 1)
        public async Task<ResultadoOperacion<LoginRespuestaDto>> LoginAsync(
            LoginDto dto, string? direccionIp, string? agenteUsuario)
        {
            try
            {
                if (dto == null)
                    return ResultadoOperacion<LoginRespuestaDto>.SetError("El DTO es nulo.");

                var usuario = await _context.Usuarios
                    .Include(u => u.Persona)
                    .Include(u => u.UsuarioRoles).ThenInclude(ur => ur.Rol)
                    .Include(u => u.Vendedor)
                    .FirstOrDefaultAsync(u => u.Correo == dto.Correo.ToLower());

                if (usuario == null)
                {
                    // M10: comparación BCrypt de relleno para que el tiempo de respuesta
                    // sea similar al caso "correo existe, contraseña incorrecta".
                    BCrypt.Net.BCrypt.Verify(dto.Contrasena, HashDummyBCrypt);
                    _logger.LogWarning(
                        "Login fallido (correo no registrado) desde {Ip}", direccionIp ?? "desconocida");
                    await _auditoria.RegistrarAsync("login.fallo", null, direccionIp, "correo no registrado");
                    return ResultadoOperacion<LoginRespuestaDto>.SetError("Correo o contraseña incorrectos.");
                }

                if (EstaBloqueado(usuario))
                    return ResultadoOperacion<LoginRespuestaDto>.SetError(
                        "Demasiados intentos fallidos. Intenta de nuevo en unos minutos.");

                if (!BCrypt.Net.BCrypt.Verify(dto.Contrasena, usuario.Contrasena))
                {
                    RegistrarFalloAcceso(usuario);
                    await _context.SaveChangesAsync();
                    _logger.LogWarning(
                        "Login fallido para {Correo} desde {Ip}", EnmascararCorreo(usuario.Correo), direccionIp ?? "desconocida");
                    await _auditoria.RegistrarAsync("login.fallo", usuario.UsuarioId, direccionIp, "clave incorrecta");
                    return ResultadoOperacion<LoginRespuestaDto>.SetError("Correo o contraseña incorrectos.");
                }

                if (PendienteActivacion(usuario))
                    return ResultadoOperacion<LoginRespuestaDto>.SetError(MensajeNoActivado);

                RegistrarExitoAcceso(usuario);
                await _context.SaveChangesAsync();

                var canal = NormalizarCanal(dto.Canal);
                return await ProcesarAccesoUsuarioAsync(usuario, direccionIp, agenteUsuario, canal: canal);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en AutenticacionServicio.");
                return ResultadoOperacion<LoginRespuestaDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // LOGIN (paso 2: validar código TOTP)
        public async Task<ResultadoOperacion<TokenRespuestaDto>> VerificarDosFactoresAsync(
            Verificar2FaRequestDto dto, string? direccionIp, string? agenteUsuario)
        {
            try
            {
                if (dto == null)
                    return ResultadoOperacion<TokenRespuestaDto>.SetError("El DTO es nulo.");

                // A2: este token usa la audiencia temporal dedicada (nunca la normal),
                // así que ni siquiera un endpoint [Authorize] lo aceptaría como sesión.
                var principal = _jwtService.ValidarTokenTemporal(dto.TokenTemporal);
                if (principal == null)
                    return ResultadoOperacion<TokenRespuestaDto>.SetError(
                        "El token temporal es inválido o expiró. Inicia sesión de nuevo.");

                if (principal.FindFirst("scope")?.Value != "2fa_pending")
                    return ResultadoOperacion<TokenRespuestaDto>.SetError(
                        "Token no autorizado para esta operación.");

                var usuarioIdStr = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (!Guid.TryParse(usuarioIdStr, out var usuarioId) || usuarioId == Guid.Empty)
                    return ResultadoOperacion<TokenRespuestaDto>.SetError("Token inválido.");

                var clave = _configuration["TwoFactor:ClaveCifrado"]!;
                var secretoPendienteCifrado = principal.FindFirst("setupSecret")?.Value;
                bool esPrimerLogin = !string.IsNullOrEmpty(secretoPendienteCifrado);

                var usuario = await _context.Usuarios
                    .Include(u => u.Persona)
                    .Include(u => u.UsuarioRoles).ThenInclude(ur => ur.Rol)
                    .Include(u => u.Vendedor)
                    .FirstOrDefaultAsync(u => u.UsuarioId == usuarioId);

                if (usuario == null)
                    return ResultadoOperacion<TokenRespuestaDto>.SetError("Usuario no encontrado.");

                if (usuario.Estado != TipoEstadoUsuario.Activo)
                    return ResultadoOperacion<TokenRespuestaDto>.SetError("Tu cuenta no está activa.");

                // Re-verificar que efectivamente requiere 2FA (defensa contra escalada de privilegios)
                var roles = usuario.UsuarioRoles.Select(ur => ur.Rol.Nombre).ToList();
                if (!roles.Any(r => ROLES_CON_2FA.Contains(r)))
                    return ResultadoOperacion<TokenRespuestaDto>.SetError(
                        "Este usuario no requiere autenticación de dos factores.");

                var canalToken = principal.FindFirst("canal")?.Value;
                var mensajeCanal = MensajeCanalInvalido(roles, NormalizarCanal(canalToken));
                if (mensajeCanal != null)
                    return ResultadoOperacion<TokenRespuestaDto>.SetError(mensajeCanal);

                // A3: bloqueo por intentos fallidos del código 2FA.
                if (usuario.Bloqueo2FaHasta.HasValue && usuario.Bloqueo2FaHasta.Value > DateTime.UtcNow)
                    return ResultadoOperacion<TokenRespuestaDto>.SetError(
                        "Demasiados intentos. Intenta de nuevo en unos minutos.");

                string secretoPlano;
                if (esPrimerLogin)
                {
                    secretoPlano = _twoFactorService.DescifrarSecreto(secretoPendienteCifrado!, clave);
                }
                else
                {
                    if (!usuario.TwoFactorEnabled || string.IsNullOrEmpty(usuario.TwoFactorSecret))
                        return ResultadoOperacion<TokenRespuestaDto>.SetError(
                            "El usuario no tiene 2FA configurado.");

                    secretoPlano = _twoFactorService.DescifrarSecreto(usuario.TwoFactorSecret, clave);
                }

                if (!_twoFactorService.ValidarCodigo(secretoPlano, dto.Codigo, out var pasoUsado))
                {
                    RegistrarFallo2Fa(usuario);
                    await _context.SaveChangesAsync();
                    return ResultadoOperacion<TokenRespuestaDto>.SetError(
                        "Código de verificación incorrecto.");
                }

                // A3: un código TOTP válido ya usado antes (replay) se rechaza, salvo en
                // el primer enrolamiento (ahí no hay paso previo que comparar).
                if (!esPrimerLogin && usuario.TotpUltimoPaso.HasValue && usuario.TotpUltimoPaso.Value == pasoUsado)
                {
                    RegistrarFallo2Fa(usuario);
                    await _context.SaveChangesAsync();
                    return ResultadoOperacion<TokenRespuestaDto>.SetError(
                        "Ese código ya fue usado. Espera al siguiente código de tu app autenticadora.");
                }

                usuario.TotpUltimoPaso = pasoUsado;
                usuario.Intentos2Fa = 0;
                usuario.Bloqueo2FaHasta = null;

                // Primer login válido → AHORA sí persistimos el secreto cifrado
                if (esPrimerLogin)
                {
                    usuario.TwoFactorSecret = secretoPendienteCifrado;
                    usuario.TwoFactorEnabled = true;
                }
                else if (!TwoFactorService.EstaCifradoGcm(usuario.TwoFactorSecret))
                {
                    usuario.TwoFactorSecret = _twoFactorService.CifrarSecreto(secretoPlano, clave);
                }

                usuario.UltimoAcceso = DateTime.UtcNow;
                var respuesta = await EmitirTokensAsync(usuario, direccionIp, agenteUsuario);
                await _context.SaveChangesAsync();

                return ResultadoOperacion<TokenRespuestaDto>.SetExito(respuesta);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en AutenticacionServicio.VerificarDosFactoresAsync");
                return ResultadoOperacion<TokenRespuestaDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────────────
        // REGISTRAR CLIENTE
        // ─────────────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<RegistroRespuestaDto>> RegistrarClienteAsync(
            RegistroClienteDto dto, string? direccionIp, string? agenteUsuario)
        {
            using var transaccion = await _context.Database.BeginTransactionAsync();
            try
            {
                if (dto == null)
                    return ResultadoOperacion<RegistroRespuestaDto>.SetError("El DTO es nulo.");

                // Honeypot anti-bot: no hay captcha visible aquí a pedido del negocio,
                // así que un campo oculto que solo los bots completan reemplaza esa capa.
                if (!string.IsNullOrWhiteSpace(dto.Sitio))
                    return ResultadoOperacion<RegistroRespuestaDto>.SetError(
                        "No pudimos completar tu registro. Intenta nuevamente.");

                var terminos = ValidarAceptacionTerminos(dto.AceptaTerminos);
                if (!terminos.Exito)
                    return ResultadoOperacion<RegistroRespuestaDto>.SetError(terminos.Mensaje);

                var clave = ContrasenaValidador.Validar(dto.Contrasena);
                if (!clave.Exito)
                    return ResultadoOperacion<RegistroRespuestaDto>.SetError(clave.Mensaje);

                var validacionComun = await ValidarRegistroComunAsync(dto.Correo, dto.Persona);
                if (!validacionComun.Exito)
                    return ResultadoOperacion<RegistroRespuestaDto>.SetError(validacionComun.Mensaje);

                var persona = dto.Persona.ToEntidad();
                _context.Personas.Add(persona);
                await _context.SaveChangesAsync();

                var usuario = CrearUsuario(persona.PersonaId, dto.Correo, dto.Contrasena, forzarCambioClave: false);
                usuario.FechaAceptacionTerminos = DateTime.UtcNow;
                usuario.VersionPoliticas = PoliticasConsentimiento.VersionVigente;
                var tokenActivacion = PrepararActivacion(usuario);
                _context.Usuarios.Add(usuario);
                await _context.SaveChangesAsync();

                _context.UsuarioRoles.Add(new UsuarioRol
                {
                    UsuarioId = usuario.UsuarioId,
                    RolId = (short)TipoRol.Cliente
                });
                await _context.SaveChangesAsync();

                await transaccion.CommitAsync();

                // Envío de correo fuera de la transacción para no demorar el commit
                var nombre = $"{persona.Nombres} {persona.ApellidoPaterno}".Trim();
                var correoEnviado = await EnviarCorreoActivacionAsync(usuario, nombre, tokenActivacion);

                return ResultadoOperacion<RegistroRespuestaDto>.SetExito(new RegistroRespuestaDto
                {
                    UsuarioId = usuario.UsuarioId,
                    Correo = usuario.Correo,
                    NombreCompleto = nombre,
                    CorreoEnviado = correoEnviado,
                    Mensaje = correoEnviado
                        ? "Revisa tu correo y pulsa ACTIVAR CUENTA. Hasta entonces no podrás ingresar."
                        : "Tu cuenta fue creada, pero no pudimos enviar el correo de activación. Vuelve a pedirlo desde el ingreso."
                });
            }
            catch (Exception ex)
            {
                await transaccion.RollbackAsync();
                _logger.LogError(ex, "Error en AutenticacionServicio.RegistrarClienteAsync");
                return ResultadoOperacion<RegistroRespuestaDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────────────
        // REGISTRAR VENDEDOR
        // ─────────────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<RegistroRespuestaDto>> RegistrarVendedorAsync(
            RegistroVendedorDto dto, string? direccionIp, string? agenteUsuario)
        {
            using var transaccion = await _context.Database.BeginTransactionAsync();
            try
            {
                if (dto == null)
                    return ResultadoOperacion<RegistroRespuestaDto>.SetError("El DTO es nulo.");

                // Honeypot anti-bot (ver RegistrarClienteAsync).
                if (!string.IsNullOrWhiteSpace(dto.Sitio))
                    return ResultadoOperacion<RegistroRespuestaDto>.SetError(
                        "No pudimos completar tu registro. Intenta nuevamente.");

                var terminos = ValidarAceptacionTerminos(dto.AceptaTerminos);
                if (!terminos.Exito)
                    return ResultadoOperacion<RegistroRespuestaDto>.SetError(terminos.Mensaje);

                var claveVendedor = ContrasenaValidador.Validar(dto.Contrasena);
                if (!claveVendedor.Exito)
                    return ResultadoOperacion<RegistroRespuestaDto>.SetError(claveVendedor.Mensaje);

                var validacionComun = await ValidarRegistroComunAsync(dto.Correo, dto.Persona);
                if (!validacionComun.Exito)
                    return ResultadoOperacion<RegistroRespuestaDto>.SetError(validacionComun.Mensaje);

                if (!CelularPeru.TryNormalizar(dto.NumeroYape, out var yapeRegistro))
                    return ResultadoOperacion<RegistroRespuestaDto>.SetError(CelularPeru.MensajeError);

                var slug = await ResolverSlugTiendaAsync(dto.NombreTienda, dto.SlugTienda);
                if (slug == null)
                    return ResultadoOperacion<RegistroRespuestaDto>.SetError("Ese nombre de tienda ya está en uso, prueba con otro.");

                var persona = dto.Persona.ToEntidad();
                _context.Personas.Add(persona);
                await _context.SaveChangesAsync();

                var usuario = CrearUsuario(persona.PersonaId, dto.Correo, dto.Contrasena, forzarCambioClave: false);
                usuario.FechaAceptacionTerminos = DateTime.UtcNow;
                usuario.VersionPoliticas = PoliticasConsentimiento.VersionVigente;
                var tokenActivacion = PrepararActivacion(usuario);
                _context.Usuarios.Add(usuario);
                await _context.SaveChangesAsync();

                // Vendedor inicia en PENDIENTE_VERIFICACION hasta que el verificador apruebe
                var vendedor = new Vendedor
                {
                    UsuarioId = usuario.UsuarioId,
                    NombreTienda = dto.NombreTienda,
                    SlugTienda = slug,
                    Biografia = dto.Biografia,
                    NumeroYape = yapeRegistro,
                    Estado = TipoEstadoVendedor.PendienteVerificacion,
                    CalificacionPromedio = 0,
                    TotalVentas = 0,
                    VendePatrones = false
                };
                _context.Vendedores.Add(vendedor);
                await _context.SaveChangesAsync();

                // Crear billetera vacía para recibir pagos
                _context.Billeteras.Add(new Billetera
                {
                    VendedorId = vendedor.VendedorId,
                    SaldoDisponible = 0,
                    SaldoPendiente = 0,
                    TotalGanado = 0,
                    TotalRetirado = 0
                });

                // Asignar ambos roles: vendedor + cliente (puede comprar también)
                _context.UsuarioRoles.AddRange(
                    new UsuarioRol { UsuarioId = usuario.UsuarioId, RolId = (short)TipoRol.Cliente },
                    new UsuarioRol { UsuarioId = usuario.UsuarioId, RolId = (short)TipoRol.Vendedor }
                );
                await _context.SaveChangesAsync();

                await transaccion.CommitAsync();

                var nombre = $"{persona.Nombres} {persona.ApellidoPaterno}".Trim();
                var correoEnviado = await EnviarCorreoActivacionAsync(usuario, nombre, tokenActivacion);

                return ResultadoOperacion<RegistroRespuestaDto>.SetExito(new RegistroRespuestaDto
                {
                    UsuarioId = usuario.UsuarioId,
                    Correo = usuario.Correo,
                    NombreCompleto = nombre,
                    CorreoEnviado = correoEnviado,
                    Mensaje = correoEnviado
                        ? "Revisa tu correo y pulsa ACTIVAR CUENTA. Hasta entonces no podrás ingresar."
                        : "Tu tienda fue creada, pero no pudimos enviar el correo de activación. Vuelve a pedirlo desde el ingreso."
                });
            }
            catch (Exception ex)
            {
                await transaccion.RollbackAsync();
                _logger.LogError(ex, "Error en AutenticacionServicio.");
                return ResultadoOperacion<RegistroRespuestaDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────────────
        // REGISTRAR ADMINISTRADOR
        // ─────────────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<RegistroRespuestaDto>> RegistrarAdministradorAsync(
            RegistroAdministradorDto dto, string? direccionIp, string? agenteUsuario)
        {
            using var transaccion = await _context.Database.BeginTransactionAsync();
            try
            {
                if (dto == null)
                    return ResultadoOperacion<RegistroRespuestaDto>.SetError("El DTO es nulo.");

                var validacionComun = await ValidarRegistroComunAsync(dto.Correo, dto.Persona);
                if (!validacionComun.Exito)
                    return ResultadoOperacion<RegistroRespuestaDto>.SetError(validacionComun.Mensaje);

                var persona = dto.Persona.ToEntidad();
                _context.Personas.Add(persona);
                await _context.SaveChangesAsync();

                var claveAuto = GenerarClaveNumerica(LONGITUD_CLAVE_AUTO);

                var usuario = CrearUsuario(persona.PersonaId, dto.Correo, claveAuto, forzarCambioClave: true);
                _context.Usuarios.Add(usuario);
                await _context.SaveChangesAsync();

                _context.UsuarioRoles.Add(new UsuarioRol
                {
                    UsuarioId = usuario.UsuarioId,
                    RolId = (short)TipoRol.Admin
                });
                await _context.SaveChangesAsync();

                await transaccion.CommitAsync();

                var nombre = $"{persona.Nombres} {persona.ApellidoPaterno}".Trim();
                var correoEnviado = await IntentarEnviarCreacionAsync(usuario.UsuarioId, dto.Correo, claveAuto);

                return ResultadoOperacion<RegistroRespuestaDto>.SetExito(new RegistroRespuestaDto
                {
                    UsuarioId = usuario.UsuarioId,
                    Correo = usuario.Correo,
                    NombreCompleto = nombre,
                    CorreoEnviado = correoEnviado,
                    Mensaje = correoEnviado
                        ? "Administrador creado. Se envió la contraseña al correo."
                        : "Administrador creado, pero no pudimos enviar el correo con la contraseña."
                });
            }
            catch (Exception ex)
            {
                await transaccion.RollbackAsync();
                _logger.LogError(ex, "Error en AutenticacionServicio.");
                return ResultadoOperacion<RegistroRespuestaDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────────────
        // RECUPERAR CLAVE: código de 6 dígitos y contraseña elegida
        // ─────────────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<string>> RecuperarClaveAsync(string correo, string? direccionIp)
        {
            const string mensajeOk =
                "Si el correo está registrado, te enviamos un código. Vence en 5 minutos.";

            try
            {
                var correoNorm = NormalizarCorreo(correo);
                if (correoNorm == null)
                    return ResultadoOperacion<string>.SetError("Ingresa un correo electrónico válido.");

                var limite = await ValidarLimiteCodigosAsync(correoNorm, direccionIp);
                if (!limite.Exito)
                    return ResultadoOperacion<string>.SetError(limite.Mensaje);

                var codigo = GenerarCodigoNumerico(RECUPERACION_DIGITOS);
                var usuario = await _context.Usuarios
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.Correo == correoNorm && u.Estado == TipoEstadoUsuario.Activo);

                if (usuario == null)
                {
                    await GuardarCodigoAsync(
                        correoNorm, codigo, direccionIp, PROPOSITO_RECUPERACION, RECUPERACION_MINUTOS);
                    return ResultadoOperacion<string>.SetExito(mensajeOk);
                }

                var enviado = await EnviarCodigoRecuperacionAsync(correoNorm, codigo);
                if (!enviado)
                    return ResultadoOperacion<string>.SetError(
                        "No pudimos enviar el código. Intenta de nuevo en unos minutos.");

                await GuardarCodigoAsync(
                    correoNorm, codigo, direccionIp, PROPOSITO_RECUPERACION, RECUPERACION_MINUTOS);

                return ResultadoOperacion<string>.SetExito(mensajeOk);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al solicitar recuperación de clave");
                return ResultadoOperacion<string>.SetError(
                    "No pudimos enviar el código. Intenta de nuevo en unos minutos.");
            }
        }

        public async Task<ResultadoOperacion<string>> VerificarRecuperacionClaveAsync(string correo, string codigo)
        {
            try
            {
                var correoNorm = NormalizarCorreo(correo);
                var codigoNorm = new string((codigo ?? string.Empty).Where(char.IsDigit).ToArray());
                if (correoNorm == null || codigoNorm.Length != RECUPERACION_DIGITOS)
                    return ResultadoOperacion<string>.SetError("Código incorrecto o vencido.");

                var registro = await _context.CodigosAccesoCorreo
                    .Where(c => c.Correo == correoNorm && !c.Usado && c.Proposito == PROPOSITO_RECUPERACION)
                    .OrderByDescending(c => c.FechaCreacion)
                    .FirstOrDefaultAsync();

                var hashReferencia = registro?.CodigoHash
                    ?? HashearSecreto(correoNorm, PROPOSITO_RECUPERACION, "000000");
                var coincide = SecretoCoincide(hashReferencia, correoNorm, PROPOSITO_RECUPERACION, codigoNorm);
                var vencido = registro == null
                    || registro.ExpiraEn < DateTime.UtcNow
                    || registro.Intentos >= OTP_MAX_INTENTOS;

                if (!coincide || vencido)
                {
                    if (registro != null)
                    {
                        registro.Intentos++;
                        if (registro.Intentos >= OTP_MAX_INTENTOS || registro.ExpiraEn < DateTime.UtcNow)
                            registro.Usado = true;
                        await _context.SaveChangesAsync();
                    }

                    return ResultadoOperacion<string>.SetError(
                        registro != null && registro.Usado && registro.Intentos >= OTP_MAX_INTENTOS
                            ? "Demasiados intentos. Solicita un código nuevo."
                            : "Código incorrecto o vencido.");
                }

                var cuentaActiva = await _context.Usuarios.AnyAsync(u =>
                    u.Correo == correoNorm && u.Estado == TipoEstadoUsuario.Activo);
                if (!cuentaActiva)
                {
                    registro!.Usado = true;
                    await _context.SaveChangesAsync();
                    return ResultadoOperacion<string>.SetError("Código incorrecto o vencido.");
                }

                var ticket = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
                    .TrimEnd('=').Replace('+', '-').Replace('/', '_');
                registro!.Usado = true;
                registro.TicketHash = HashearSecreto(correoNorm, "ticket-recuperacion", ticket);
                registro.TicketExpira = DateTime.UtcNow.AddMinutes(RECUPERACION_MINUTOS);
                await _context.SaveChangesAsync();

                return ResultadoOperacion<string>.SetExito(ticket);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al verificar código de recuperación");
                return ResultadoOperacion<string>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<bool>> ConfirmarRecuperacionClaveAsync(
            string correo, string ticket, string contrasenaNueva)
        {
            try
            {
                var correoNorm = NormalizarCorreo(correo);
                var ticketNorm = (ticket ?? string.Empty).Trim();
                if (correoNorm == null || ticketNorm.Length < 20)
                    return ResultadoOperacion<bool>.SetError("El código venció. Solicita uno nuevo.");

                var validacion = ContrasenaValidador.Validar(contrasenaNueva);
                if (!validacion.Exito)
                    return ResultadoOperacion<bool>.SetError(validacion.Mensaje);

                var ticketHash = HashearSecreto(correoNorm, "ticket-recuperacion", ticketNorm);
                var registro = await _context.CodigosAccesoCorreo
                    .Where(c => c.Correo == correoNorm
                        && c.Proposito == PROPOSITO_RECUPERACION
                        && c.TicketHash == ticketHash)
                    .FirstOrDefaultAsync();

                if (registro == null || registro.TicketExpira == null || registro.TicketExpira < DateTime.UtcNow)
                    return ResultadoOperacion<bool>.SetError("El código venció. Solicita uno nuevo.");

                var usuario = await _context.Usuarios
                    .FirstOrDefaultAsync(u => u.Correo == correoNorm && u.Estado == TipoEstadoUsuario.Activo);
                if (usuario == null)
                    return ResultadoOperacion<bool>.SetError("El código venció. Solicita uno nuevo.");

                usuario.Contrasena = BCrypt.Net.BCrypt.HashPassword(contrasenaNueva);
                usuario.ForzarCambioClave = false;
                usuario.CorreoConfirmado = true;
                registro.TicketHash = null;
                registro.TicketExpira = null;

                var sesiones = await _context.TokensRefresco
                    .Where(t => t.UsuarioId == usuario.UsuarioId && !t.Revocado)
                    .ToListAsync();
                foreach (var sesion in sesiones)
                    sesion.Revocado = true;

                await _context.SaveChangesAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al confirmar recuperación de clave");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        private async Task<bool> EnviarCodigoRecuperacionAsync(string correo, string codigo)
        {
            var cuerpo = PlantillasCorreoDefault.Envolver($@"
            <p style=""margin:0 0 8px;text-align:center;"">Tu código para recuperar la contraseña es</p>
            <p style=""margin:0 0 16px;text-align:center;font-size:32px;letter-spacing:0.35em;font-weight:700;"">{System.Net.WebUtility.HtmlEncode(codigo)}</p>
            <p style=""margin:0;text-align:center;font-size:13px;color:#555555;"">
              Vence en 5 minutos. Si pides otro, este deja de servir.
              Si no pediste este código, ignora este mensaje.
            </p>");

            return await _email.EnviarHtmlAsync(correo, correo, "Código para recuperar tu contraseña", cuerpo);
        }

        // ─────────────────────────────────────────────────────────────
        // CAMBIAR CONTRASEÑA (usuario autenticado)
        // ─────────────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<bool>> CambiarPasswordAsync(
            Guid usuarioId, string contrasenaActual, string contrasenaNueva)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(contrasenaActual))
                    return ResultadoOperacion<bool>.SetError("La contraseña actual es requerida.");

                var validacionNueva = ContrasenaValidador.Validar(contrasenaNueva);
                if (!validacionNueva.Exito)
                    return ResultadoOperacion<bool>.SetError(validacionNueva.Mensaje);

                if (contrasenaActual == contrasenaNueva)
                    return ResultadoOperacion<bool>.SetError(
                        "La contraseña nueva debe ser diferente a la actual.");

                var usuario = await _context.Usuarios
                    .FirstOrDefaultAsync(u => u.UsuarioId == usuarioId);

                if (usuario == null)
                    return ResultadoOperacion<bool>.SetError("Usuario no encontrado.");

                // Mismo bloqueo por intentos que el login: con una sesión robada no se
                // puede adivinar la contraseña actual sin límite.
                if (EstaBloqueado(usuario))
                    return ResultadoOperacion<bool>.SetError(
                        "Demasiados intentos fallidos. Intenta de nuevo en unos minutos.");

                if (!BCrypt.Net.BCrypt.Verify(contrasenaActual, usuario.Contrasena))
                {
                    RegistrarFalloAcceso(usuario);
                    await _context.SaveChangesAsync();
                    await _auditoria.RegistrarAsync("clave.cambio_fallo", usuario.UsuarioId, null, null);
                    return ResultadoOperacion<bool>.SetError("La contraseña actual es incorrecta.");
                }

                if (BCrypt.Net.BCrypt.Verify(contrasenaNueva, usuario.Contrasena))
                    return ResultadoOperacion<bool>.SetError("La nueva contraseña debe ser distinta de la actual.");

                RegistrarExitoAcceso(usuario);
                usuario.Contrasena = BCrypt.Net.BCrypt.HashPassword(contrasenaNueva);
                usuario.ForzarCambioClave = false;

                // M9: un cambio de contraseña invalida el resto de sesiones abiertas
                // (si alguien más tenía un refresh token, deja de servir).
                await RevocarTokensRefrescoAsync(usuario.UsuarioId);

                await _context.SaveChangesAsync();

                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en AutenticacionServicio.CambiarContrasenaAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────────────
        // ESTABLECER CONTRASEÑA INICIAL (sin sesión, tras registro)
        // ─────────────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<bool>> EstablecerContrasenaInicialAsync(
            string correo, string contrasenaActual, string contrasenaNueva)
        {
            // C2: mensaje único y genérico — no distingue "no existe", "ya tiene
            // contraseña", "código vencido" o "código incorrecto", para no filtrar
            // el estado de la cuenta a quien está adivinando códigos.
            const string MENSAJE_GENERICO = "El código ingresado no es correcto o ya venció.";

            try
            {
                if (string.IsNullOrWhiteSpace(correo))
                    return ResultadoOperacion<bool>.SetError("El correo es obligatorio.");

                if (string.IsNullOrWhiteSpace(contrasenaActual))
                    return ResultadoOperacion<bool>.SetError("El código del correo es obligatorio.");

                var validacionNueva = ContrasenaValidador.Validar(contrasenaNueva);
                if (!validacionNueva.Exito)
                    return ResultadoOperacion<bool>.SetError(validacionNueva.Mensaje);

                if (contrasenaActual == contrasenaNueva)
                    return ResultadoOperacion<bool>.SetError(
                        "La contraseña nueva debe ser diferente al código del correo.");

                var correoNorm = correo.Trim().ToLower();
                var usuario = await _context.Usuarios
                    .FirstOrDefaultAsync(u => u.Correo == correoNorm);

                if (usuario == null)
                {
                    BCrypt.Net.BCrypt.Verify(contrasenaActual, HashDummyBCrypt);
                    return ResultadoOperacion<bool>.SetError(MENSAJE_GENERICO);
                }

                if (EstaBloqueado(usuario))
                    return ResultadoOperacion<bool>.SetError(
                        "Demasiados intentos. Intenta de nuevo en unos minutos.");

                // C2: ya no tiene clave temporal pendiente, o venció (24h) → mismo
                // mensaje genérico que "código incorrecto".
                if (!usuario.ForzarCambioClave
                    || usuario.ClaveTemporalExpira == null
                    || usuario.ClaveTemporalExpira.Value < DateTime.UtcNow)
                {
                    return ResultadoOperacion<bool>.SetError(MENSAJE_GENERICO);
                }

                if (!BCrypt.Net.BCrypt.Verify(contrasenaActual, usuario.Contrasena))
                {
                    RegistrarFalloAcceso(usuario);
                    await _context.SaveChangesAsync();
                    return ResultadoOperacion<bool>.SetError(MENSAJE_GENERICO);
                }

                usuario.Contrasena = BCrypt.Net.BCrypt.HashPassword(contrasenaNueva);
                usuario.ForzarCambioClave = false;
                usuario.ClaveTemporalExpira = null;
                usuario.CorreoConfirmado = true;
                RegistrarExitoAcceso(usuario);

                // M9: una clave nueva invalida las sesiones abiertas con la anterior.
                await RevocarTokensRefrescoAsync(usuario.UsuarioId);

                await _context.SaveChangesAsync();

                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en AutenticacionServicio.EstablecerContrasenaAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────────────
        // REFRESCAR TOKEN
        // ─────────────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<TokenRespuestaDto>> RefrescarTokenAsync(
            string refreshToken, string? direccionIp, string? agenteUsuario)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(refreshToken))
                    return ResultadoOperacion<TokenRespuestaDto>.SetError("Refresh token requerido.");

                var hash = _jwtService.HashearRefreshToken(refreshToken);

                var tokenBd = await _context.TokensRefresco
                    .Include(t => t.Usuario).ThenInclude(u => u.Persona)
                    .Include(t => t.Usuario).ThenInclude(u => u.UsuarioRoles).ThenInclude(ur => ur.Rol)
                    .Include(t => t.Usuario).ThenInclude(u => u.Vendedor)
                    .FirstOrDefaultAsync(t => t.TokenHash == hash);

                if (tokenBd == null)
                    return ResultadoOperacion<TokenRespuestaDto>.SetError("Refresh token inválido.");

                if (tokenBd.Revocado)
                    return ResultadoOperacion<TokenRespuestaDto>.SetError("Refresh token revocado.");

                if (tokenBd.ExpiraEn < DateTime.UtcNow)
                    return ResultadoOperacion<TokenRespuestaDto>.SetError("Refresh token expirado.");

                if (tokenBd.Usuario.Estado != TipoEstadoUsuario.Activo)
                    return ResultadoOperacion<TokenRespuestaDto>.SetError("Tu cuenta no está activa.");

                // Rotación: revocamos el viejo y emitimos uno nuevo
                tokenBd.Revocado = true;

                var respuesta = await EmitirTokensAsync(tokenBd.Usuario, direccionIp, agenteUsuario);
                await _context.SaveChangesAsync();

                return ResultadoOperacion<TokenRespuestaDto>.SetExito(respuesta);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en AutenticacionServicio.");
                return ResultadoOperacion<TokenRespuestaDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────────────
        // LOGOUT
        // ─────────────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<bool>> LogoutAsync(Guid usuarioId, string refreshToken)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(refreshToken))
                    return ResultadoOperacion<bool>.SetError("Refresh token requerido.");

                var hash = _jwtService.HashearRefreshToken(refreshToken);
                var tokenBd = await _context.TokensRefresco
                    .FirstOrDefaultAsync(t => t.TokenHash == hash);

                if (tokenBd == null)
                    return ResultadoOperacion<bool>.SetExito(true); // ya no existe, idempotente

                // B2: logout sólo puede revocar un refresh token del propio usuario
                // autenticado — nunca el de otra cuenta.
                if (tokenBd.UsuarioId != usuarioId)
                    return ResultadoOperacion<bool>.SetExito(true); // idempotente, no revela nada

                tokenBd.Revocado = true;
                await _context.SaveChangesAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en AutenticacionServicio.");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ─────────────────────────────────────────────────────────────
        // ¿EXISTE ALGÚN ADMINISTRADOR?
        // (Útil para el bootstrap inicial — crear el primer admin sin auth)
        // ─────────────────────────────────────────────────────────────
        public async Task<ResultadoOperacion<bool>> ExisteAdministradorAsync()
        {
            try
            {
                var existe = await _context.UsuarioRoles
                    .AnyAsync(ur => ur.RolId == (short)TipoRol.Admin);
                return ResultadoOperacion<bool>.SetExito(existe);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en AutenticacionServicio.");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        // ═════════════════════════════════════════════════════════════
        // HELPERS PRIVADOS
        // ═════════════════════════════════════════════════════════════

        private static ResultadoOperacion<bool> ValidarAceptacionTerminos(bool aceptaTerminos)
        {
            if (!aceptaTerminos)
                return ResultadoOperacion<bool>.SetError(
                    "Debes aceptar los términos y condiciones para crear la cuenta.");

            return ResultadoOperacion<bool>.SetExito(true);
        }

        private async Task<ResultadoOperacion<bool>> ValidarRegistroComunAsync(string correo, PersonaDto personaDto)
        {
            // Validar campos de Persona con la lógica de dominio del modelo
            var personaTemp = personaDto.ToEntidad();
            var validacionPersona = personaTemp.Validar();
            if (!validacionPersona.Exito)
                return ResultadoOperacion<bool>.SetError(validacionPersona.Mensaje);

            // Correo único
            if (await _context.Usuarios.AnyAsync(u => u.Correo == correo.ToLower()))
                return ResultadoOperacion<bool>.SetError("Ya existe una cuenta con este correo.");

            if (!string.IsNullOrWhiteSpace(personaDto.NumeroDocumento))
            {
                var tipoDocumento = (TipoDocumentoIdentidad)personaDto.TipoDocumento.Id;
                var documento = Persona.NormalizarDocumento(tipoDocumento, personaDto.NumeroDocumento);
                if (await _context.Personas.AnyAsync(p =>
                        p.TipoDocumento == tipoDocumento &&
                        p.NumeroDocumento == documento))
                    return ResultadoOperacion<bool>.SetError("Ya existe una persona registrada con este documento.");
            }

            return ResultadoOperacion<bool>.SetExito(true);
        }

        private static Usuario CrearUsuario(Guid personaId, string correo, string contrasena, bool forzarCambioClave = false)
        {
            return new Usuario
            {
                UsuarioId = Guid.NewGuid(),
                PersonaId = personaId,
                Correo = correo.ToLower(),
                Contrasena = BCrypt.Net.BCrypt.HashPassword(contrasena),
                CorreoConfirmado = false,
                ForzarCambioClave = forzarCambioClave,
                // C2: la clave temporal (6 dígitos) vence a las 24h; pasado ese plazo,
                // "establecer-contrasena-inicial" la rechaza aunque el BCrypt coincida.
                ClaveTemporalExpira = forzarCambioClave
                    ? DateTime.UtcNow.AddHours(CLAVE_TEMPORAL_HORAS)
                    : null,
                Estado = TipoEstadoUsuario.Activo,
                FechaAlta = DateTime.UtcNow
            };
        }

        /// <summary>
        /// Clave temporal de 6 dígitos numéricos para enviar por correo
        /// (registro y recuperación). Fácil de copiar e ingresar.
        /// </summary>
        private static string GenerarClaveNumerica(int longitud = LONGITUD_CLAVE_AUTO)
        {
            if (longitud < 4) longitud = 4;

            var rng = System.Security.Cryptography.RandomNumberGenerator.Create();
            var chars = new char[longitud];
            var buf = new byte[longitud];
            rng.GetBytes(buf);
            for (int i = 0; i < longitud; i++)
                chars[i] = (char)('0' + (buf[i] % 10));
            return new string(chars);
        }

        /// <summary>
        /// Genera una clave alfanumérica criptográficamente segura.
        /// Garantiza al menos: 1 mayúscula, 1 minúscula y 1 dígito —
        /// para cumplir las políticas habituales de "contraseña fuerte".
        /// Usada internamente (p. ej. cuentas Google), no se muestra al usuario.
        /// </summary>
        private static string GenerarClaveAleatoria(int longitud)
        {
            if (longitud < 6) longitud = 6;

            const string MAY = "ABCDEFGHJKLMNPQRSTUVWXYZ";   // sin I,O
            const string MIN = "abcdefghijkmnpqrstuvwxyz";   // sin l,o
            const string NUM = "23456789";                   // sin 0,1
            const string TODO = MAY + MIN + NUM;

            var rng = System.Security.Cryptography.RandomNumberGenerator.Create();
            char Pick(string set)
            {
                var buf = new byte[4];
                rng.GetBytes(buf);
                var idx = (int)(BitConverter.ToUInt32(buf, 0) % (uint)set.Length);
                return set[idx];
            }

            var chars = new char[longitud];
            chars[0] = Pick(MAY);
            chars[1] = Pick(MIN);
            chars[2] = Pick(NUM);
            for (int i = 3; i < longitud; i++) chars[i] = Pick(TODO);

            // Fisher–Yates shuffle para no exponer la posición fija
            for (int i = chars.Length - 1; i > 0; i--)
            {
                var buf = new byte[4];
                rng.GetBytes(buf);
                var j = (int)(BitConverter.ToUInt32(buf, 0) % (uint)(i + 1));
                (chars[i], chars[j]) = (chars[j], chars[i]);
            }
            return new string(chars);
        }

        /// <summary>
        /// Envía el correo de creación de usuario y devuelve si tuvo éxito.
        /// El registro NO se revierte si el correo falla — el admin podrá
        /// regenerar la clave manualmente.
        /// </summary>
        private async Task<bool> IntentarEnviarCreacionAsync(
            Guid usuarioId, string correo, string clave)
        {
            try
            {
                await _notificacionServicio.CrearAsync(
                    usuarioId,
                    TipoNotificacion.CreacionUsuario,
                    "¡Bienvenido a Artesanías Perú!",
                    "Tu cuenta fue creada correctamente.",
                    null,
                    plantillaEmail: PlantillaCorreo.CreacionUsuario,
                    placeholdersEmail: new Dictionary<string, string>
                    {
                        ["usuario"] = correo,
                        ["clave"] = clave
                    });
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Genera access token + refresh token, guarda el refresh hasheado en BD
        /// y devuelve el DTO con todo lo que el cliente necesita para renderizar.
        /// </summary>
        private async Task<TokenRespuestaDto> EmitirTokensAsync(
            Usuario usuario, string? direccionIp, string? agenteUsuario,
            bool omitirForzarCambioClave = false)
        {
            var roles = usuario.UsuarioRoles.Select(ur => ur.Rol.Nombre).ToList();
            var vendedorId = usuario.Vendedor?.VendedorId;

            var (token, expira) = _jwtService.GenerarToken(
                usuario.UsuarioId,
                usuario.Correo,
                usuario.PersonaId,
                roles,
                vendedorId,
                DURACION_TOKEN_MINUTOS);

            var refreshPlano = _jwtService.GenerarRefreshToken();
            var refreshHash = _jwtService.HashearRefreshToken(refreshPlano);

            // A5: a una cuenta de invitado se le da una sesión corta (1 día en vez de
            // 30) — si compra y nunca confirma su correo, la sesión expira sola.
            var duracionRefrescoDias = usuario.EsInvitado
                ? DURACION_REFRESH_INVITADO_DIAS
                : DURACION_REFRESH_DIAS;

            _context.TokensRefresco.Add(new TokenRefresco
            {
                UsuarioId = usuario.UsuarioId,
                TokenHash = refreshHash,
                ExpiraEn = DateTime.UtcNow.AddDays(duracionRefrescoDias),
                Revocado = false,
                FechaEmision = DateTime.UtcNow,
                DireccionIp = direccionIp,
                AgenteUsuario = agenteUsuario
            });

            var nombreCompleto = $"{usuario.Persona.Nombres} {usuario.Persona.ApellidoPaterno} {usuario.Persona.ApellidoMaterno}"
                .Replace("  ", " ").Trim();

            return new TokenRespuestaDto
            {
                Token = token,
                RefreshToken = refreshPlano,
                ExpiraEn = expira,
                UsuarioId = usuario.UsuarioId,
                Correo = usuario.Correo,
                NombreCompleto = nombreCompleto,
                Roles = roles,
                VendedorId = vendedorId,
                ForzarCambioClave = omitirForzarCambioClave ? false : usuario.ForzarCambioClave,
                Persona = usuario.Persona.ToDto()
            };
        }

        private static string NormalizarCanal(string? canal) =>
            string.Equals(canal, "admin", StringComparison.OrdinalIgnoreCase) ? "admin" : "tienda";

        /// <summary>
        /// El personal (ADMIN, VERIFICADOR) solo entra por el panel. La tienda rechaza esas cuentas.
        /// </summary>
        private static string? MensajeCanalInvalido(IEnumerable<string> roles, string canal)
        {
            var esPersonal = roles.Any(r => ROLES_CON_2FA.Contains(r));
            if (canal == "admin" && !esPersonal)
                return "Esta cuenta no tiene acceso al panel de administración.";
            if (canal != "admin" && esPersonal)
                return "Las cuentas de administración ingresan solo por el panel de administración.";
            return null;
        }

        private async Task<ResultadoOperacion<LoginRespuestaDto>> ProcesarAccesoUsuarioAsync(
            Usuario usuario,
            string? direccionIp,
            string? agenteUsuario,
            bool esLoginExterno = false,
            string canal = "tienda")
        {
            if (usuario.Estado != TipoEstadoUsuario.Activo)
                return ResultadoOperacion<LoginRespuestaDto>.SetError(
                    "Tu cuenta no está activa. Comunícate con el administrador.");

            canal = NormalizarCanal(canal);
            var roles = usuario.UsuarioRoles.Select(ur => ur.Rol.Nombre).ToList();
            var mensajeCanal = MensajeCanalInvalido(roles, canal);
            if (mensajeCanal != null)
                return ResultadoOperacion<LoginRespuestaDto>.SetError(mensajeCanal);

            var requiere2Fa = roles.Any(r => ROLES_CON_2FA.Contains(r));

            if (!requiere2Fa)
            {
                var primerIngreso = usuario.UltimoAcceso == null;
                usuario.UltimoAcceso = DateTime.UtcNow;
                var token = await EmitirTokensAsync(
                    usuario, direccionIp, agenteUsuario, omitirForzarCambioClave: esLoginExterno);
                await _context.SaveChangesAsync();
                return ResultadoOperacion<LoginRespuestaDto>.SetExito(new LoginRespuestaDto
                {
                    Requiere2Fa = false,
                    PrimerIngreso = primerIngreso,
                    Token = token
                });
            }

            var clave = _configuration["TwoFactor:ClaveCifrado"]!;
            var emisor = _configuration["TwoFactor:Emisor"] ?? "TiendaVirtual";

            if (!usuario.TwoFactorEnabled || string.IsNullOrEmpty(usuario.TwoFactorSecret))
            {
                // M11: el QR no se entrega hasta que el correo esté confirmado
                // (establecer contraseña con el código del mail, o entrar con código).
                if (!usuario.CorreoConfirmado)
                {
                    return ResultadoOperacion<LoginRespuestaDto>.SetError(
                        "Primero confirma tu correo. Crea tu contraseña con el código de 6 dígitos que te enviamos y vuelve a iniciar sesión.");
                }

                var secretoNuevo = _twoFactorService.GenerarSecreto();
                var secretoCifrado = _twoFactorService.CifrarSecreto(secretoNuevo, clave);
                var tokenTemporalSetup = _jwtService.GenerarTokenTemporal2Fa(
                    usuario.UsuarioId, secretoCifrado, canal: canal);

                return ResultadoOperacion<LoginRespuestaDto>.SetExito(new LoginRespuestaDto
                {
                    Requiere2Fa = true,
                    DebeConfigurar = true,
                    TokenTemporal = tokenTemporalSetup,
                    QrBase64 = _twoFactorService.GenerarQrComoBase64(secretoNuevo, usuario.Correo, emisor),
                    SecretoManual = secretoNuevo,
                    Mensaje = "Escanea el código QR con tu app autenticadora (Google Authenticator, Authy, etc.) e ingresa el código de 6 dígitos."
                });
            }

            var tokenTemporal = _jwtService.GenerarTokenTemporal2Fa(usuario.UsuarioId, canal: canal);
            return ResultadoOperacion<LoginRespuestaDto>.SetExito(new LoginRespuestaDto
            {
                Requiere2Fa = true,
                DebeConfigurar = false,
                TokenTemporal = tokenTemporal,
                Mensaje = "Ingresa el código de 6 dígitos de tu app autenticadora."
            });
        }

        private async Task<ResultadoOperacion<GoogleTokenPayload>> ValidarTokenGoogleAsync(string idToken)
        {
            if (string.IsNullOrWhiteSpace(idToken))
                return ResultadoOperacion<GoogleTokenPayload>.SetError("Token de Google inválido.");

            return await _googleAuth.ValidarIdTokenAsync(idToken);
        }

        private IQueryable<Usuario> QueryUsuarioConRelaciones() =>
            _context.Usuarios
                .Include(u => u.Persona)
                .Include(u => u.UsuarioRoles).ThenInclude(ur => ur.Rol)
                .Include(u => u.Vendedor);

        // ─────────────────────────────────────────────────────────────
        // C2 / A4+M12: bloqueo por intentos fallidos (login y
        // establecer-contrasena-inicial comparten el mismo contador).
        // ─────────────────────────────────────────────────────────────
        private static bool EstaBloqueado(Usuario usuario) =>
            usuario.BloqueadoHasta.HasValue && usuario.BloqueadoHasta.Value > DateTime.UtcNow;

        private static void RegistrarFalloAcceso(Usuario usuario)
        {
            usuario.IntentosFallidosAcceso++;
            if (usuario.IntentosFallidosAcceso >= MAX_INTENTOS_ACCESO)
            {
                usuario.BloqueadoHasta = DateTime.UtcNow.AddMinutes(BLOQUEO_ACCESO_MINUTOS);
                usuario.IntentosFallidosAcceso = 0;
            }
        }

        private static void RegistrarExitoAcceso(Usuario usuario)
        {
            usuario.IntentosFallidosAcceso = 0;
            usuario.BloqueadoHasta = null;
        }

        // ─────────────────────────────────────────────────────────────
        // A3: bloqueo por intentos fallidos del código 2FA (TOTP).
        // ─────────────────────────────────────────────────────────────
        private static void RegistrarFallo2Fa(Usuario usuario)
        {
            usuario.Intentos2Fa++;
            if (usuario.Intentos2Fa >= MAX_INTENTOS_2FA)
            {
                usuario.Bloqueo2FaHasta = DateTime.UtcNow.AddMinutes(BLOQUEO_2FA_MINUTOS);
                usuario.Intentos2Fa = 0;
            }
        }

        /// <summary>
        /// M9/A5: revoca todas las sesiones (refresh tokens) activas de un usuario.
        /// No hace SaveChangesAsync — el llamador decide cuándo persistir.
        /// </summary>
        private async Task RevocarTokensRefrescoAsync(Guid usuarioId)
        {
            var tokens = await _context.TokensRefresco
                .Where(t => t.UsuarioId == usuarioId && !t.Revocado)
                .ToListAsync();
            foreach (var token in tokens)
                token.Revocado = true;
        }

        /// <summary>M10/B12: enmascara un correo para que no quede en texto plano en logs.</summary>
        private static string EnmascararCorreo(string? correo)
        {
            if (string.IsNullOrWhiteSpace(correo)) return "(sin correo)";
            var arroba = correo.IndexOf('@');
            if (arroba <= 1) return "***" + correo[Math.Max(0, arroba)..];
            return correo[0] + "***" + correo[(arroba - 1)..];
        }
    }
}
