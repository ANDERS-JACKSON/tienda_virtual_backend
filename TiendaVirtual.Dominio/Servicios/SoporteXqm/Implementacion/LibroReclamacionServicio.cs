using Microsoft.EntityFrameworkCore;
using TiendaVirtual.Dominio.Modelo.SoporteXqm;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.SoporteXqm;

namespace TiendaVirtual.Dominio.Servicios.SoporteXqm.Implementacion
{
    public class LibroReclamacionServicio : ILibroReclamacionServicio
    {
        private static readonly HashSet<string> Tipos = new(StringComparer.OrdinalIgnoreCase) { "reclamo", "queja" };
        private static readonly HashSet<string> Bienes = new(StringComparer.OrdinalIgnoreCase) { "producto", "servicio" };
        private static readonly HashSet<string> Documentos = new(StringComparer.OrdinalIgnoreCase) { "DNI", "CE", "PASAPORTE", "RUC" };

        private readonly TiendaVirtualDbContext _context;
        private readonly IEmailServicio _email;

        public LibroReclamacionServicio(TiendaVirtualDbContext context, IEmailServicio email)
        {
            _context = context;
            _email = email;
        }

        public async Task<ResultadoOperacion<ConstanciaLibroDto>> RegistrarAsync(RegistrarLibroReclamacionDto dto)
        {
            var error = Validar(dto);
            if (error != null) return ResultadoOperacion<ConstanciaLibroDto>.SetError(error);

            var ahora = DateTime.UtcNow;
            var hoja = new LibroReclamacion
            {
                LibroReclamacionId = Guid.NewGuid(),
                Tipo = dto.Tipo.Trim().ToLowerInvariant(),
                NombreConsumidor = dto.NombreConsumidor.Trim(),
                TipoDocumento = dto.TipoDocumento.Trim().ToUpperInvariant(),
                NumeroDocumento = dto.NumeroDocumento.Trim(),
                Domicilio = dto.Domicilio.Trim(),
                Correo = dto.Correo.Trim(),
                Telefono = string.IsNullOrWhiteSpace(dto.Telefono) ? null : dto.Telefono.Trim(),
                EsMenorDeEdad = dto.EsMenorDeEdad,
                NombreApoderado = dto.EsMenorDeEdad ? dto.NombreApoderado?.Trim() : null,
                BienContratado = dto.BienContratado.Trim().ToLowerInvariant(),
                DescripcionBien = dto.DescripcionBien.Trim(),
                MontoReclamado = dto.MontoReclamado,
                NumeroOrden = string.IsNullOrWhiteSpace(dto.NumeroOrden) ? null : dto.NumeroOrden.Trim(),
                Detalle = dto.Detalle.Trim(),
                PedidoConsumidor = dto.PedidoConsumidor.Trim(),
                Estado = "pendiente",
                Fecha = ahora,
                FechaLimiteRespuesta = SumarDiasHabiles(ahora, 15),
            };

            await using var tx = await _context.Database.BeginTransactionAsync();
            var anio = ahora.Year;
            var prefijo = $"LR-{anio}-";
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

            var enviada = await _email.EnviarHtmlAsync(
                hoja.Correo,
                hoja.NombreConsumidor,
                $"Constancia de tu {hoja.Tipo} {hoja.Numero}",
                $"<p>Hola {hoja.NombreConsumidor}, registramos tu {hoja.Tipo} con el número <strong>{hoja.Numero}</strong>.</p>" +
                $"<p>Te responderemos a más tardar el {hoja.FechaLimiteRespuesta:dd/MM/yyyy}.</p>");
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
                "CE" when numero.Length < 9 => "El carné de extranjería no es válido.",
                "PASAPORTE" when numero.Length < 6 => "El pasaporte no es válido.",
                _ => null,
            };
            if (doc != null) return doc;
            var tel = dto.Telefono?.Trim();
            if (!string.IsNullOrEmpty(tel) && (tel.Length != 9 || !tel.All(char.IsDigit)))
                return "El teléfono debe tener 9 dígitos.";
            if (dto.EsMenorDeEdad && string.IsNullOrWhiteSpace(dto.NombreApoderado))
                return "Si eres menor de edad, indica el nombre de tu padre, madre o apoderado.";
            if (string.IsNullOrWhiteSpace(dto.NombreConsumidor)
                || string.IsNullOrWhiteSpace(dto.Domicilio)
                || string.IsNullOrWhiteSpace(dto.Correo)
                || string.IsNullOrWhiteSpace(dto.DescripcionBien)
                || string.IsNullOrWhiteSpace(dto.Detalle)
                || string.IsNullOrWhiteSpace(dto.PedidoConsumidor))
                return "Completa los campos obligatorios.";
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
