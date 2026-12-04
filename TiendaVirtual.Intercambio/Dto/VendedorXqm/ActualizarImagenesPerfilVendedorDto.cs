using System.ComponentModel.DataAnnotations;

namespace TiendaVirtual.Intercambio.Dto.VendedorXqm
{
    /// <summary>
    /// Actualización parcial del logo tras subirlo.
    /// Solo se modifican los campos enviados con valor.
    /// </summary>
    public class ActualizarImagenesPerfilVendedorDto
    {
        [MaxLength(500)]
        public string? LogoUrl { get; set; }

        /// <summary>Si es true, deja la tienda sin logo.</summary>
        public bool QuitarLogo { get; set; }
    }
}
