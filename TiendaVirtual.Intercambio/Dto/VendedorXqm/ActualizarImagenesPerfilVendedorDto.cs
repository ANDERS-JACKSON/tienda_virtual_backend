using System.ComponentModel.DataAnnotations;

namespace TiendaVirtual.Intercambio.Dto.VendedorXqm
{
    /// <summary>
    /// Actualización parcial de logo/banner tras subir a Cloudinary.
    /// Solo se modifican los campos enviados con valor.
    /// </summary>
    public class ActualizarImagenesPerfilVendedorDto
    {
        [MaxLength(500)]
        public string? LogoUrl { get; set; }

        [MaxLength(500)]
        public string? BannerUrl { get; set; }

        /// <summary>Si es true, deja la tienda sin logo.</summary>
        public bool QuitarLogo { get; set; }

        /// <summary>Si es true, deja la tienda sin banner.</summary>
        public bool QuitarBanner { get; set; }
    }
}
