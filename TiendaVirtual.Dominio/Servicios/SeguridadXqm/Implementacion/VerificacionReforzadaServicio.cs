using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Servicios.Sistema;

namespace TiendaVirtual.Dominio.Servicios.SeguridadXqm.Implementacion
{
    public class VerificacionReforzadaServicio : IVerificacionReforzadaServicio
    {
        private const int MaxIntentos = 5;
        private const int BloqueoMinutos = 15;

        private readonly TiendaVirtualDbContext _context;
        private readonly ITwoFactorService _twoFactor;
        private readonly IConfiguration _configuration;
        private readonly IAuditoriaServicio _auditoria;
        private readonly ILogger<VerificacionReforzadaServicio> _logger;

        public VerificacionReforzadaServicio(
            TiendaVirtualDbContext context,
            ITwoFactorService twoFactor,
            IConfiguration configuration,
            IAuditoriaServicio auditoria,
            ILogger<VerificacionReforzadaServicio> logger)
        {
            _context = context;
            _twoFactor = twoFactor;
            _configuration = configuration;
            _auditoria = auditoria;
            _logger = logger;
        }

        public async Task<string?> VerificarAsync(Guid adminId, string? codigo)
        {
            var limpio = new string((codigo ?? string.Empty).Where(char.IsDigit).ToArray());
            if (limpio.Length != 6)
                return "Esta acción requiere el código de 6 dígitos de tu app autenticadora.";

            var admin = await _context.Usuarios
                .Include(u => u.UsuarioRoles).ThenInclude(ur => ur.Rol)
                .FirstOrDefaultAsync(u => u.UsuarioId == adminId);

            if (admin == null || admin.Estado != TipoEstadoUsuario.Activo
                || !admin.UsuarioRoles.Any(ur => ur.Rol.Nombre == "ADMIN"))
                return "No tienes permiso para realizar esta acción.";

            if (!admin.TwoFactorEnabled || string.IsNullOrEmpty(admin.TwoFactorSecret))
                return "Configura tu verificación en dos pasos antes de realizar esta acción.";

            if (admin.Bloqueo2FaHasta.HasValue && admin.Bloqueo2FaHasta.Value > DateTime.UtcNow)
                return "Demasiados intentos con el código. Intenta de nuevo en unos minutos.";

            try
            {
                var clave = _configuration["TwoFactor:ClaveCifrado"]!;
                var secreto = _twoFactor.DescifrarSecreto(admin.TwoFactorSecret, clave);
                var valido = _twoFactor.ValidarCodigo(secreto, limpio, out var paso);

                // Anti-replay: un código ya usado (en el login o en otra acción) no vale.
                if (!valido || (admin.TotpUltimoPaso.HasValue && admin.TotpUltimoPaso.Value >= paso))
                {
                    admin.Intentos2Fa++;
                    if (admin.Intentos2Fa >= MaxIntentos)
                    {
                        admin.Bloqueo2FaHasta = DateTime.UtcNow.AddMinutes(BloqueoMinutos);
                        admin.Intentos2Fa = 0;
                    }
                    await _context.SaveChangesAsync();
                    await _auditoria.RegistrarAsync("stepup.fallo", adminId, null, null);
                    return valido
                        ? "Ese código ya fue usado. Espera el siguiente código de tu app."
                        : "El código de verificación no es correcto.";
                }

                admin.TotpUltimoPaso = paso;
                admin.Intentos2Fa = 0;
                admin.Bloqueo2FaHasta = null;
                await _context.SaveChangesAsync();
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en verificación reforzada para {AdminId}", adminId);
                return "No se pudo validar el código. Intenta nuevamente.";
            }
        }
    }
}
