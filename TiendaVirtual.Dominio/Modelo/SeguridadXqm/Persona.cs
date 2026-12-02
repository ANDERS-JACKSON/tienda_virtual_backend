using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Utilidad;
using TiendaVirtual.Intercambio;

namespace TiendaVirtual.Dominio.Modelo.SeguridadXqm
{
    public class Persona
    {
        public Guid PersonaId { get; set; }

        [EnumValorValido]
        public TipoDocumentoIdentidad TipoDocumento { get; set; }

        public string? NumeroDocumento { get; set; }

        public string? ApellidoPaterno { get; set; }
        public string? ApellidoMaterno { get; set; }

        [Required]
        public string Nombres { get; set; } = null!;

        public TipoSexo? Sexo { get; set; }
        public DateOnly? FechaNacimiento { get; set; }
        public string? Telefono { get; set; }
        public string? CorreoElectronico { get; set; }

        // Relaciones
        public virtual ICollection<Usuario> Usuarios { get; set; } = new List<Usuario>();
        public virtual ICollection<Direccion> Direcciones { get; set; } = new List<Direccion>();

        /// <summary>
        /// Regla única por tipo de documento (la API la publica en /Enumeracion para el formulario).
        /// DNI: 8 dígitos. CE: 12 dígitos. Pasaporte: 6 a 12 letras o números.
        /// </summary>
        public static (int Minimo, int Maximo, bool Alfanumerico) ReglaDocumento(TipoDocumentoIdentidad tipo) => tipo switch
        {
            TipoDocumentoIdentidad.DNI => (8, 8, false),
            TipoDocumentoIdentidad.CarnetExtranjeria => (12, 12, false),
            TipoDocumentoIdentidad.Pasaporte => (6, 12, true),
            _ => (1, 20, false),
        };

        /// <summary>Quita espacios/guiones; los alfanuméricos van en mayúsculas.</summary>
        public static string NormalizarDocumento(TipoDocumentoIdentidad tipo, string? valor)
        {
            var crudo = valor ?? string.Empty;
            return ReglaDocumento(tipo).Alfanumerico
                ? new string(crudo.Where(char.IsAsciiLetterOrDigit).ToArray()).ToUpperInvariant()
                : new string(crudo.Where(char.IsAsciiDigit).ToArray());
        }

        public static string? ValidarNumeroDocumento(TipoDocumentoIdentidad tipo, string numero)
        {
            var (min, max, alfa) = ReglaDocumento(tipo);
            if (alfa ? !numero.All(char.IsAsciiLetterOrDigit) : !numero.All(char.IsAsciiDigit))
                return alfa ? "El pasaporte solo puede tener letras y números" : "El número de documento solo lleva números";
            if (numero.Length < min || numero.Length > max)
                return min == max
                    ? $"El número de documento debe tener {min} dígitos"
                    : $"El número de documento debe tener entre {min} y {max} caracteres";
            return null;
        }

        public ResultadoOperacion<bool> Validar()
        {
            var respuesta = EntidadValidador.ValidarCamposRequeridos(this);
            if (respuesta.Exito)
            {
                if (string.IsNullOrWhiteSpace(ApellidoPaterno))
                    return ResultadoOperacion<bool>.SetError("Los apellidos son obligatorios");

                if (!string.IsNullOrWhiteSpace(NumeroDocumento))
                {
                    var error = ValidarNumeroDocumento(TipoDocumento, NumeroDocumento);
                    if (error != null)
                        return ResultadoOperacion<bool>.SetError(error);
                }

                if (FechaNacimiento.HasValue && FechaNacimiento > DateOnly.FromDateTime(DateTime.Now))
                    return ResultadoOperacion<bool>.SetError("La fecha de nacimiento no puede ser mayor a la fecha actual");
            }
            return respuesta;
        }
    }
}
