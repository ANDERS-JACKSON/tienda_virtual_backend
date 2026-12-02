using System.ComponentModel.DataAnnotations;
using TiendaVirtual.Intercambio.Dto.Sistema;

namespace TiendaVirtual.Intercambio.Dto.SeguridadXqm
{
    public class UsuarioAdminListadoDto
    {
        public Guid UsuarioId { get; set; }
        public string Correo { get; set; } = null!;
        public string NombreCompleto { get; set; } = null!;
        public string? DocumentoIdentidad { get; set; }
        public List<string> Roles { get; set; } = new();
        public bool Activo { get; set; }
        public DateTime FechaCreacion { get; set; }
        public DateTime? UltimoAcceso { get; set; }
    }

    public class UsuarioAdminDetalleDto : UsuarioAdminListadoDto
    {
        public string? Telefono { get; set; }
        public DateTime? FechaNacimiento { get; set; }
        public int? VendedorId { get; set; }
        public string? NombreTienda { get; set; }
        public int TotalOrdenes { get; set; }
        public decimal TotalGastado { get; set; }
        public bool Tiene2FA { get; set; }
    }

    public class AsignarRolDto
    {
        public int RolId { get; set; }
        /// <summary>Código TOTP del admin que ejecuta (obligatorio para otorgar ADMIN/VERIFICADOR).</summary>
        public string? CodigoVerificacion { get; set; }
    }

    public class CrearUsuarioAdminDto
    {
        [Required]
        public string Nombres { get; set; } = null!;

        [Required]
        public string ApellidoPaterno { get; set; } = null!;

        public string? ApellidoMaterno { get; set; }
        public string? Telefono { get; set; }
        public EnumeracionDto? TipoDocumento { get; set; }
        public string? NumeroDocumento { get; set; }

        [Required, EmailAddress]
        public string Correo { get; set; } = null!;

        [Required]
        public string Contrasena { get; set; } = null!;

        public bool Activo { get; set; } = true;
        public List<string> Roles { get; set; } = new();

        /// <summary>Código TOTP del admin que crea (obligatorio si se otorga ADMIN/VERIFICADOR).</summary>
        public string? CodigoVerificacion { get; set; }
    }

    /// <summary>Cuerpo opcional de acciones sensibles sobre usuarios (step-up).</summary>
    public class AccionSensibleDto
    {
        public string? CodigoVerificacion { get; set; }
    }
}
