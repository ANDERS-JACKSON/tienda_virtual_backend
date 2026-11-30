using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Modelo.SeguridadXqm;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.SeguridadXqm;

namespace TiendaVirtual.Dominio.Servicios.SeguridadXqm.Implementacion
{
    public partial class AutenticacionServicio
    {
        internal const string MensajeNoActivado =
            "Este usuario aún no ha sido activado. Verifica tu casilla de correo, te hemos enviado un mail para que actives tu cuenta.";

        internal static bool PendienteActivacion(Usuario usuario) =>
            !usuario.CorreoConfirmado
            && usuario.ActivadoEn == null
            && !string.IsNullOrEmpty(usuario.TokenActivacionHash);

        public async Task<ResultadoOperacion<ActivacionCuentaRespuestaDto>> ActivarCuentaAsync(string token)
        {
            try
            {
                var limpio = (token ?? string.Empty).Trim().ToLowerInvariant();
                if (!Regex.IsMatch(limpio, "^[a-f0-9]{64}$"))
                    return ResultadoOperacion<ActivacionCuentaRespuestaDto>.SetError(
                        "Este enlace de activación ya no es válido. Solicita uno nuevo.");

                var hash = HashActivacion(limpio);
                var usuario = await _context.Usuarios
                    .FirstOrDefaultAsync(u => u.TokenActivacionHash == hash);

                if (usuario == null)
                    return ResultadoOperacion<ActivacionCuentaRespuestaDto>.SetError(
                        "Este enlace de activación ya no es válido. Solicita uno nuevo.");

                if (usuario.Estado != TipoEstadoUsuario.Activo)
                    return ResultadoOperacion<ActivacionCuentaRespuestaDto>.SetError(
                        "Esta cuenta no puede ingresar.");

                if (usuario.CorreoConfirmado || usuario.ActivadoEn != null)
                {
                    LimpiarTokenActivacion(usuario);
                    await _context.SaveChangesAsync();
                    return ResultadoOperacion<ActivacionCuentaRespuestaDto>.SetExito(new ActivacionCuentaRespuestaDto
                    {
                        Mensaje = "Tu cuenta ya estaba activa. Ya puedes iniciar sesión.",
                        Activada = false,
                        YaActiva = true
                    });
                }

                if (usuario.TokenActivacionExpira == null || usuario.TokenActivacionExpira < DateTime.UtcNow)
                    return ResultadoOperacion<ActivacionCuentaRespuestaDto>.SetError(
                        "Este enlace de activación ya venció. Solicita uno nuevo para activar tu cuenta.");

                usuario.CorreoConfirmado = true;
                usuario.ActivadoEn = DateTime.UtcNow;
                LimpiarTokenActivacion(usuario);
                await _context.SaveChangesAsync();

                return ResultadoOperacion<ActivacionCuentaRespuestaDto>.SetExito(new ActivacionCuentaRespuestaDto
                {
                    Mensaje = "Tu cuenta fue activada. Ya puedes iniciar sesión.",
                    Activada = true,
                    YaActiva = false
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al activar la cuenta");
                return ResultadoOperacion<ActivacionCuentaRespuestaDto>.SetError(
                    "Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<string>> ReenviarActivacionAsync(string correo)
        {
            const string silencio =
                "Si tu cuenta está pendiente de activación, te enviamos un nuevo enlace. Revisa tu correo y la carpeta de spam.";
            try
            {
                var correoNorm = (correo ?? string.Empty).Trim().ToLowerInvariant();
                var usuario = await _context.Usuarios
                    .Include(u => u.Persona)
                    .FirstOrDefaultAsync(u => u.Correo == correoNorm);

                if (usuario != null && PendienteActivacion(usuario))
                {
                    var token = PrepararActivacion(usuario);
                    await _context.SaveChangesAsync();
                    var nombre = $"{usuario.Persona?.Nombres} {usuario.Persona?.ApellidoPaterno}".Trim();
                    await EnviarCorreoActivacionAsync(usuario, nombre, token);
                }

                return ResultadoOperacion<string>.SetExito(silencio);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al reenviar la activación");
                return ResultadoOperacion<string>.SetExito(silencio);
            }
        }

        private static string PrepararActivacion(Usuario usuario)
        {
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            usuario.TokenActivacionHash = HashActivacion(token);
            usuario.TokenActivacionExpira = DateTime.UtcNow.AddHours(48);
            usuario.CorreoConfirmado = false;
            usuario.ActivadoEn = null;
            return token;
        }

        private static void LimpiarTokenActivacion(Usuario usuario)
        {
            usuario.TokenActivacionHash = null;
            usuario.TokenActivacionExpira = null;
        }

        private static string HashActivacion(string token) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

        private async Task<bool> EnviarCorreoActivacionAsync(Usuario usuario, string nombre, string token)
        {
            try
            {
                var baseUrl = (_configuration["Tienda:UrlPublica"] ?? "http://localhost:5173").TrimEnd('/');
                var enlace = $"{baseUrl}/activar-cuenta?token={Uri.EscapeDataString(token)}";
                var primer = nombre.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "Hola";

                await _notificacionServicio.CrearAsync(
                    usuario.UsuarioId,
                    TipoNotificacion.CreacionUsuario,
                    "Activa tu cuenta",
                    "Te enviamos el enlace para activar tu cuenta.",
                    null,
                    plantillaEmail: PlantillaCorreo.ActivarCuenta,
                    placeholdersEmail: new Dictionary<string, string>
                    {
                        ["nombre"] = primer,
                        ["enlaceHtml"] = enlace
                    });
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No se pudo enviar el correo de activación a {Correo}", usuario.Correo);
                return false;
            }
        }

        private async Task<string?> ResolverSlugTiendaAsync(string nombre, string? slugPedido)
        {
            var pedido = string.IsNullOrWhiteSpace(slugPedido);
            var baseSlug = pedido ? SlugDesdeNombre(nombre) : slugPedido!.Trim().ToLowerInvariant();
            if (!Regex.IsMatch(baseSlug, "^[a-z0-9]+(?:-[a-z0-9]+)*$"))
                return null;

            if (!await _context.Vendedores.AnyAsync(v => v.SlugTienda == baseSlug))
                return baseSlug;

            if (!pedido)
                return null;

            for (var i = 2; i < 50; i++)
            {
                var candidato = $"{baseSlug}-{i}";
                if (candidato.Length > 150) break;
                if (!await _context.Vendedores.AnyAsync(v => v.SlugTienda == candidato))
                    return candidato;
            }

            return null;
        }

        private static string SlugDesdeNombre(string nombre)
        {
            var form = (nombre ?? string.Empty).Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (var c in form)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                    continue;
                if (char.IsLetterOrDigit(c))
                    sb.Append(c);
                else if (sb.Length > 0 && sb[^1] != '-')
                    sb.Append('-');
            }

            var slug = sb.ToString().Trim('-');
            if (slug.Length > 140)
                slug = slug[..140].Trim('-');
            return string.IsNullOrEmpty(slug) ? "tienda" : slug;
        }
    }
}
