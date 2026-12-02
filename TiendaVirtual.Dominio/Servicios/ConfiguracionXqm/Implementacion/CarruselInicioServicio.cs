using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TiendaVirtual.Dominio.Modelo.ConfiguracionXqm;
using TiendaVirtual.Dominio.Utilidad;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.ConfiguracionXqm;

namespace TiendaVirtual.Dominio.Servicios.ConfiguracionXqm.Implementacion
{
    public class CarruselInicioServicio : ICarruselInicioServicio
    {
        private const int MaxSlides = 12;
        private readonly TiendaVirtualDbContext _context;
        private readonly ILogger<CarruselInicioServicio> _logger;

        public CarruselInicioServicio(
            TiendaVirtualDbContext context,
            ILogger<CarruselInicioServicio> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<ResultadoOperacion<List<CarruselInicioDto>>> ListarActivosAsync()
        {
            try
            {
                var items = await _context.CarruselesInicio.AsNoTracking()
                    .Where(c => c.Activo)
                    .OrderBy(c => c.Orden)
                    .ThenBy(c => c.CarruselInicioId)
                    .Select(c => new CarruselInicioDto
                    {
                        CarruselInicioId = c.CarruselInicioId,
                        ImagenUrl = c.ImagenUrl,
                        Titulo = c.Titulo,
                        Subtitulo = c.Subtitulo,
                        EnlaceUrl = c.EnlaceUrl,
                        TextoBoton = c.TextoBoton,
                        SoloImagen = c.SoloImagen,
                        ImagenMovilUrl = c.ImagenMovilUrl,
                        TextoAlt = c.TextoAlt,
                        TextoBotonSecundario = c.TextoBotonSecundario,
                        EnlaceSecundarioUrl = c.EnlaceSecundarioUrl,
                        PosicionContenido = c.PosicionContenido,
                        ColorTexto = c.ColorTexto,
                        MostrarDegradado = c.MostrarDegradado,
                        Orden = c.Orden
                    })
                    .ToListAsync();

                return ResultadoOperacion<List<CarruselInicioDto>>.SetExito(items);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error listando carrusel de inicio público");
                return ResultadoOperacion<List<CarruselInicioDto>>.SetError(
                    "Ocurrió un error al obtener el carrusel.");
            }
        }

        public async Task<ResultadoOperacion<List<CarruselInicioAdminDto>>> ListarTodosAdminAsync()
        {
            try
            {
                var items = await _context.CarruselesInicio.AsNoTracking()
                    .OrderBy(c => c.Orden)
                    .ThenBy(c => c.CarruselInicioId)
                    .ToListAsync();

                return ResultadoOperacion<List<CarruselInicioAdminDto>>.SetExito(
                    items.Select(MapearAdmin).ToList());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error listando carrusel de inicio admin");
                return ResultadoOperacion<List<CarruselInicioAdminDto>>.SetError(
                    "Ocurrió un error al obtener el carrusel.");
            }
        }

        public async Task<ResultadoOperacion<CarruselInicioAdminDto>> CrearAsync(CrearCarruselInicioDto dto)
        {
            try
            {
                if (dto == null || string.IsNullOrWhiteSpace(dto.ImagenUrl))
                    return ResultadoOperacion<CarruselInicioAdminDto>.SetError(
                        "La imagen es obligatoria.");
                if (!IdentificadorMedia.EsValido(dto.ImagenUrl))
                    return ResultadoOperacion<CarruselInicioAdminDto>.SetError(IdentificadorMedia.MensajeError);

                var total = await _context.CarruselesInicio.CountAsync();
                if (total >= MaxSlides)
                    return ResultadoOperacion<CarruselInicioAdminDto>.SetError(
                        $"Solo se permiten {MaxSlides} imágenes en el carrusel.");

                if (!string.IsNullOrWhiteSpace(dto.ImagenMovilUrl) && !IdentificadorMedia.EsValido(dto.ImagenMovilUrl))
                    return ResultadoOperacion<CarruselInicioAdminDto>.SetError(IdentificadorMedia.MensajeError);

                var errorEnlace = ErrorEnlaces(dto.EnlaceUrl, dto.EnlaceSecundarioUrl);
                if (errorEnlace != null)
                    return ResultadoOperacion<CarruselInicioAdminDto>.SetError(errorEnlace);

                var maxOrden = await _context.CarruselesInicio.MaxAsync(c => (int?)c.Orden) ?? 0;
                var entidad = new CarruselInicio
                {
                    ImagenUrl = dto.ImagenUrl.Trim(),
                    Titulo = NormalizarOpcional(dto.Titulo, 120),
                    Subtitulo = NormalizarOpcional(dto.Subtitulo, 300),
                    EnlaceUrl = NormalizarOpcional(dto.EnlaceUrl, 500),
                    TextoBoton = NormalizarOpcional(dto.TextoBoton, 80),
                    SoloImagen = dto.SoloImagen,
                    ImagenMovilUrl = NormalizarOpcional(dto.ImagenMovilUrl, 500),
                    TextoAlt = NormalizarOpcional(dto.TextoAlt, 250),
                    TextoBotonSecundario = NormalizarOpcional(dto.TextoBotonSecundario, 80),
                    EnlaceSecundarioUrl = NormalizarOpcional(dto.EnlaceSecundarioUrl, 500),
                    PosicionContenido = NormalizarPosicion(dto.PosicionContenido),
                    ColorTexto = NormalizarColor(dto.ColorTexto),
                    MostrarDegradado = dto.MostrarDegradado,
                    Activo = dto.Activo,
                    Orden = dto.Orden ?? (maxOrden + 1)
                };

                _context.CarruselesInicio.Add(entidad);
                await _context.SaveChangesAsync();
                return ResultadoOperacion<CarruselInicioAdminDto>.SetExito(MapearAdmin(entidad));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando slide de carrusel");
                return ResultadoOperacion<CarruselInicioAdminDto>.SetError(
                    "Ocurrió un error al crear la imagen del carrusel.");
            }
        }

        public async Task<ResultadoOperacion<CarruselInicioAdminDto>> ActualizarAsync(
            int id, ActualizarCarruselInicioDto dto)
        {
            try
            {
                if (dto == null || string.IsNullOrWhiteSpace(dto.ImagenUrl))
                    return ResultadoOperacion<CarruselInicioAdminDto>.SetError(
                        "La imagen es obligatoria.");
                if (!IdentificadorMedia.EsValido(dto.ImagenUrl))
                    return ResultadoOperacion<CarruselInicioAdminDto>.SetError(IdentificadorMedia.MensajeError);
                if (!string.IsNullOrWhiteSpace(dto.ImagenMovilUrl) && !IdentificadorMedia.EsValido(dto.ImagenMovilUrl))
                    return ResultadoOperacion<CarruselInicioAdminDto>.SetError(IdentificadorMedia.MensajeError);

                var entidad = await _context.CarruselesInicio.FindAsync(id);
                if (entidad == null)
                    return ResultadoOperacion<CarruselInicioAdminDto>.SetError(
                        "Imagen del carrusel no encontrada.");

                var errorEnlace = ErrorEnlaces(dto.EnlaceUrl, dto.EnlaceSecundarioUrl);
                if (errorEnlace != null)
                    return ResultadoOperacion<CarruselInicioAdminDto>.SetError(errorEnlace);

                entidad.ImagenUrl = dto.ImagenUrl.Trim();
                entidad.Titulo = NormalizarOpcional(dto.Titulo, 120);
                entidad.Subtitulo = NormalizarOpcional(dto.Subtitulo, 300);
                entidad.EnlaceUrl = NormalizarOpcional(dto.EnlaceUrl, 500);
                entidad.TextoBoton = NormalizarOpcional(dto.TextoBoton, 80);
                entidad.SoloImagen = dto.SoloImagen;
                entidad.ImagenMovilUrl = NormalizarOpcional(dto.ImagenMovilUrl, 500);
                entidad.TextoAlt = NormalizarOpcional(dto.TextoAlt, 250);
                entidad.TextoBotonSecundario = NormalizarOpcional(dto.TextoBotonSecundario, 80);
                entidad.EnlaceSecundarioUrl = NormalizarOpcional(dto.EnlaceSecundarioUrl, 500);
                entidad.PosicionContenido = NormalizarPosicion(dto.PosicionContenido);
                entidad.ColorTexto = NormalizarColor(dto.ColorTexto);
                entidad.MostrarDegradado = dto.MostrarDegradado;
                entidad.Activo = dto.Activo;
                entidad.Orden = dto.Orden;

                await _context.SaveChangesAsync();
                return ResultadoOperacion<CarruselInicioAdminDto>.SetExito(MapearAdmin(entidad));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando slide de carrusel {Id}", id);
                return ResultadoOperacion<CarruselInicioAdminDto>.SetError(
                    "Ocurrió un error al actualizar la imagen del carrusel.");
            }
        }

        public async Task<ResultadoOperacion<bool>> ActivarAsync(int id)
        {
            try
            {
                var entidad = await _context.CarruselesInicio.FindAsync(id);
                if (entidad == null)
                    return ResultadoOperacion<bool>.SetError("Imagen del carrusel no encontrada.");
                entidad.Activo = true;
                await _context.SaveChangesAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error activando slide de carrusel {Id}", id);
                return ResultadoOperacion<bool>.SetError("Ocurrió un error al activar la imagen.");
            }
        }

        public async Task<ResultadoOperacion<bool>> DesactivarAsync(int id)
        {
            try
            {
                var entidad = await _context.CarruselesInicio.FindAsync(id);
                if (entidad == null)
                    return ResultadoOperacion<bool>.SetError("Imagen del carrusel no encontrada.");
                entidad.Activo = false;
                await _context.SaveChangesAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error desactivando slide de carrusel {Id}", id);
                return ResultadoOperacion<bool>.SetError("Ocurrió un error al desactivar la imagen.");
            }
        }

        public async Task<ResultadoOperacion<bool>> EliminarAsync(int id)
        {
            try
            {
                var entidad = await _context.CarruselesInicio.FindAsync(id);
                if (entidad == null)
                    return ResultadoOperacion<bool>.SetError("Imagen del carrusel no encontrada.");

                _context.CarruselesInicio.Remove(entidad);
                await _context.SaveChangesAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando slide de carrusel {Id}", id);
                return ResultadoOperacion<bool>.SetError("Ocurrió un error al eliminar la imagen.");
            }
        }

        private static string? NormalizarOpcional(string? valor, int max)
        {
            if (string.IsNullOrWhiteSpace(valor)) return null;
            var t = valor.Trim();
            return t.Length <= max ? t : t[..max];
        }

        private static string NormalizarPosicion(string? valor) =>
            valor?.Trim().ToLowerInvariant() switch
            {
                CarruselInicio.PosicionIzquierda => CarruselInicio.PosicionIzquierda,
                CarruselInicio.PosicionDerecha => CarruselInicio.PosicionDerecha,
                _ => CarruselInicio.PosicionCentro
            };

        private static string NormalizarColor(string? valor) =>
            valor?.Trim().ToLowerInvariant() == CarruselInicio.ColorOscuro
                ? CarruselInicio.ColorOscuro
                : CarruselInicio.ColorClaro;

        private static CarruselInicioAdminDto MapearAdmin(CarruselInicio c) => new()
        {
            CarruselInicioId = c.CarruselInicioId,
            ImagenUrl = c.ImagenUrl,
            Titulo = c.Titulo,
            Subtitulo = c.Subtitulo,
            EnlaceUrl = c.EnlaceUrl,
            TextoBoton = c.TextoBoton,
            SoloImagen = c.SoloImagen,
            ImagenMovilUrl = c.ImagenMovilUrl,
            TextoAlt = c.TextoAlt,
            TextoBotonSecundario = c.TextoBotonSecundario,
            EnlaceSecundarioUrl = c.EnlaceSecundarioUrl,
            PosicionContenido = c.PosicionContenido,
            ColorTexto = c.ColorTexto,
            MostrarDegradado = c.MostrarDegradado,
            Activo = c.Activo,
            Orden = c.Orden
        };

        private static string? ErrorEnlaces(string? principal, string? secundario)
        {
            if (!string.IsNullOrWhiteSpace(principal) && !TiendaVirtual.Dominio.Utilidad.EnlaceSeguro.EsValido(principal))
                return "El enlace principal debe ser una ruta interna (/catalogo) o una URL https://.";
            if (!string.IsNullOrWhiteSpace(secundario) && !TiendaVirtual.Dominio.Utilidad.EnlaceSeguro.EsValido(secundario))
                return "El enlace del botón secundario debe ser una ruta interna (/novedades) o una URL https://.";
            return null;
        }
    }
}
