using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TiendaVirtual.Intercambio.Dto.VendedorXqm
{
    public class ActualizarPerfilVendedorDto
    {
        [Required]
        [MaxLength(150)]
        public string NombreTienda { get; set; } = null!;

        [MaxLength(1000)]
        public string? Biografia { get; set; }

        [MaxLength(500)]
        public string? LogoUrl { get; set; }

        [MaxLength(20)]
        public string? NumeroYape { get; set; }

        [MaxLength(20)]
        public string? NumeroWhatsapp { get; set; }

        /// <summary>Código ubigeo del distrito (6 dígitos). Vacío = quitar ubicación.</summary>
        [MaxLength(6)]
        public string? DistritoId { get; set; }

        /// <summary>Dirección exacta. null = no enviada (se conserva); vacía = quitar.</summary>
        [MaxLength(200)]
        public string? Direccion { get; set; }

        /// <summary>Referencia opcional. null = no enviada (se conserva); vacía = quitar.</summary>
        [MaxLength(150)]
        public string? ReferenciaDireccion { get; set; }
    }
}
