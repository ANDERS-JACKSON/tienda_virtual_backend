using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace TiendaVirtual.Dominio.Servicios.Sistema.Implementacion
{
    public class JwtTokenService
    {
        private readonly IConfiguration _configuration;

        public JwtTokenService(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        /// <summary>
        /// Genera un access token JWT con los datos del usuario y sus roles.
        /// Si el usuario es vendedor, incluye también su vendedorId en los claims.
        /// </summary>
        public (string Token, DateTime ExpiraEn) GenerarToken(
            Guid usuarioId,
            string correo,
            Guid personaId,
            List<string> roles,
            int? vendedorId = null,
            int duracionMinutos = 60)
        {
            var jwtSettings = _configuration.GetSection("Jwt");
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings["Key"]!));

            var claims = new List<Claim>
            {
                // Claims estándar de JWT
                new Claim(JwtRegisteredClaimNames.Sub, usuarioId.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, correo),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),

                // Claims personalizados
                new Claim(ClaimTypes.NameIdentifier, usuarioId.ToString()),
                new Claim("personaId", personaId.ToString()),
                new Claim("correo", correo)
            };

            // Roles del usuario (ADMIN, CLIENTE, VENDEDOR, VERIFICADOR)
            foreach (var rol in roles)
                claims.Add(new Claim(ClaimTypes.Role, rol));

            // Si es vendedor, incluir su ID para filtrar productos/órdenes en las queries
            if (vendedorId.HasValue)
                claims.Add(new Claim("vendedorId", vendedorId.Value.ToString()));

            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
            var expiraEn = DateTime.UtcNow.AddMinutes(duracionMinutos);

            var token = new JwtSecurityToken(
                issuer: jwtSettings["Issuer"],
                audience: jwtSettings["Audience"],
                claims: claims,
                notBefore: DateTime.UtcNow,
                expires: expiraEn,
                signingCredentials: creds
            );

            return (new JwtSecurityTokenHandler().WriteToken(token), expiraEn);
        }

        /// <summary>
        /// Genera un refresh token aleatorio criptográficamente seguro.
        /// El valor en plano se devuelve al cliente; el HASH es lo que se guarda en BD.
        /// </summary>
        public string GenerarRefreshToken()
        {
            var bytes = new byte[64];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(bytes);
            return Convert.ToBase64String(bytes);
        }

        /// <summary>
        /// Calcula el SHA-256 del refresh token para guardarlo en BD.
        /// Así, aunque alguien acceda a la tabla token_refresco, no puede usar los tokens.
        /// </summary>
        public string HashearRefreshToken(string token)
        {
            using var sha = SHA256.Create();
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(token));
            return Convert.ToBase64String(bytes);
        }


        /// <summary>
        /// Audiencia distinta para tokens temporales (2FA pendiente / ticket de registro
        /// por correo). El pipeline normal de autenticación sólo acepta la audiencia
        /// estándar (Jwt:Audience), así que un token temporal jamás es válido como
        /// bearer token de un endpoint protegido: la propia validación de audiencia de
        /// JwtBearer lo rechaza con 401 antes de llegar a cualquier controlador.
        /// </summary>
        private static string ObtenerAudienciaTemporal(string? audienciaNormal) => $"{audienciaNormal}.temporal";

        /// <summary>
        /// Token temporal corto (10 min) que solo sirve para validar 2FA.
        /// Si traes setupSecret, indica que es el primer enrolamiento.
        /// </summary>
        public string GenerarTokenTemporal2Fa(
            Guid usuarioId, string? setupSecret = null, int duracionMinutos = 10, string? canal = null)
        {
            var jwtSettings = _configuration.GetSection("Jwt");
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings["Key"]!));

            var claims = new List<Claim>
    {
        new Claim(JwtRegisteredClaimNames.Sub, usuarioId.ToString()),
        new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        new Claim(ClaimTypes.NameIdentifier, usuarioId.ToString()),
        new Claim("scope", "2fa_pending")
    };

            if (!string.IsNullOrEmpty(setupSecret))
                claims.Add(new Claim("setupSecret", setupSecret));

            if (!string.IsNullOrEmpty(canal))
                claims.Add(new Claim("canal", canal));

            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
            var token = new JwtSecurityToken(
                issuer: jwtSettings["Issuer"],
                audience: ObtenerAudienciaTemporal(jwtSettings["Audience"]),
                claims: claims,
                notBefore: DateTime.UtcNow,
                expires: DateTime.UtcNow.AddMinutes(duracionMinutos),
                signingCredentials: creds);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        /// <summary>
        /// Ticket corto que solo prueba que el correo recibió el código.
        /// No incluye roles ni identificador de usuario: no abre sesión.
        /// </summary>
        public string GenerarTicketRegistroCorreo(string correo, int duracionMinutos = 20)
        {
            var jwtSettings = _configuration.GetSection("Jwt");
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings["Key"]!));
            var correoNorm = correo.Trim().ToLowerInvariant();

            var claims = new List<Claim>
            {
                new Claim(JwtRegisteredClaimNames.Sub, correoNorm),
                new Claim(JwtRegisteredClaimNames.Email, correoNorm),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim("correo", correoNorm),
                new Claim("scope", "registro_correo")
            };

            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
            var token = new JwtSecurityToken(
                issuer: jwtSettings["Issuer"],
                audience: ObtenerAudienciaTemporal(jwtSettings["Audience"]),
                claims: claims,
                notBefore: DateTime.UtcNow,
                expires: DateTime.UtcNow.AddMinutes(duracionMinutos),
                signingCredentials: creds);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        public string? LeerCorreoTicketRegistro(string? token)
        {
            if (string.IsNullOrWhiteSpace(token))
                return null;

            var principal = ValidarTokenTemporal(token);
            if (principal == null)
                return null;

            if (principal.FindFirst("scope")?.Value != "registro_correo")
                return null;

            var correo = principal.FindFirst(JwtRegisteredClaimNames.Email)?.Value
                         ?? principal.FindFirst("correo")?.Value;

            return string.IsNullOrWhiteSpace(correo) ? null : correo.Trim().ToLowerInvariant();
        }

        /// <summary>
        /// Valida un token normal (access token de sesión) y devuelve sus claims.
        /// Devuelve null si es inválido, expiró, o es un token temporal (2FA/registro):
        /// estos usan una audiencia distinta y nunca pasan esta validación.
        /// </summary>
        public ClaimsPrincipal? ValidarToken(string token)
        {
            var jwtSettings = _configuration.GetSection("Jwt");
            return ValidarTokenConAudiencia(token, jwtSettings["Audience"]);
        }

        /// <summary>
        /// Valida específicamente un token temporal (2FA pendiente o ticket de registro
        /// por correo). Estos tokens tienen su propia audiencia y jamás sirven como
        /// bearer token de un endpoint normal (ver <see cref="ObtenerAudienciaTemporal"/>).
        /// </summary>
        public ClaimsPrincipal? ValidarTokenTemporal(string token)
        {
            var jwtSettings = _configuration.GetSection("Jwt");
            return ValidarTokenConAudiencia(token, ObtenerAudienciaTemporal(jwtSettings["Audience"]));
        }

        private ClaimsPrincipal? ValidarTokenConAudiencia(string token, string? audienciaEsperada)
        {
            var jwtSettings = _configuration.GetSection("Jwt");
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings["Key"]!));

            var parameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                RequireSignedTokens = true,
                RequireExpirationTime = true,
                ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
                ValidIssuer = jwtSettings["Issuer"],
                ValidAudience = audienciaEsperada,
                IssuerSigningKey = key,
                ClockSkew = TimeSpan.Zero
            };

            try
            {
                return new JwtSecurityTokenHandler().ValidateToken(token, parameters, out _);
            }
            catch { return null; }
        }
    }
}
