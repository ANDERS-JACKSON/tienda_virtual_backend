using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TiendaVirtual.Intercambio.Dto.SeguridadXqm
{
    public class RegistroVendedorDto
    {
        [Required]
        [EmailAddress]
        public string Correo { get; set; } = null!;

        [Required]
        public PersonaDto Persona { get; set; } = null!;

        /// <summary>Misma contraseña del registro de cliente. La tienda no entra hasta activar el correo.</summary>
        [Required]
        [MaxLength(100)]
        public string Contrasena { get; set; } = null!;

        [Required]
        [MaxLength(150)]
        public string NombreTienda { get; set; } = null!;

        /// <summary>Si llega vacío se arma a partir del nombre de la tienda.</summary>
        [MaxLength(150)]
        public string? SlugTienda { get; set; }

        [MaxLength(1000)]
        public string? Biografia { get; set; }

        [MaxLength(20)]
        public string? NumeroYape { get; set; }

        public bool AceptaTerminos { get; set; }

        /// <summary>
        /// Campo honeypot anti-bot: debe permanecer vacío. Ver RegistroClienteDto.
        /// </summary>
        public string? Sitio { get; set; }
    }
}
