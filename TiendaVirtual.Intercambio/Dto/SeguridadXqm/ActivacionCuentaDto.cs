using System.ComponentModel.DataAnnotations;

namespace TiendaVirtual.Intercambio.Dto.SeguridadXqm
{
    public class ActivarCuentaDto
    {
        [Required]
        public string Token { get; set; } = null!;
    }

    public class ReenviarActivacionDto
    {
        [Required]
        [EmailAddress]
        public string Correo { get; set; } = null!;
    }

    public class ActivacionCuentaRespuestaDto
    {
        public string Mensaje { get; set; } = null!;
        public bool Activada { get; set; }
        public bool YaActiva { get; set; }
    }
}
