using System.ComponentModel.DataAnnotations;

namespace TiendaVirtual.Intercambio.Dto.VentaXqm
{
    public class PuntoRecojoDto
    {
        public int PuntoRecojoId { get; set; }
        public string Nombre { get; set; } = null!;
        public string? Horario { get; set; }
        public string Direccion { get; set; } = null!;
        public string? Referencia { get; set; }
        public string? Telefono { get; set; }
        public string? UrlMapa { get; set; }
        public string? UbigeoDepartamento { get; set; }
        public string? UbigeoProvincia { get; set; }
        public string? UbigeoDistrito { get; set; }
        public string? Departamento { get; set; }
        public string? Provincia { get; set; }
        public string? Distrito { get; set; }
        public bool Activo { get; set; }
        public int Orden { get; set; }
    }

    public class GuardarPuntoRecojoDto
    {
        [Required, MaxLength(150)]
        public string Nombre { get; set; } = null!;

        [MaxLength(200)]
        public string? Horario { get; set; }

        [Required, MaxLength(300)]
        public string Direccion { get; set; } = null!;

        [MaxLength(300)]
        public string? Referencia { get; set; }

        [MaxLength(20)]
        public string? Telefono { get; set; }

        [MaxLength(500)]
        public string? UrlMapa { get; set; }

        [MaxLength(2)]
        public string? UbigeoDepartamento { get; set; }

        [MaxLength(4)]
        public string? UbigeoProvincia { get; set; }

        [MaxLength(6)]
        public string? UbigeoDistrito { get; set; }

        [MaxLength(100)]
        public string? Departamento { get; set; }

        [MaxLength(100)]
        public string? Provincia { get; set; }

        [MaxLength(100)]
        public string? Distrito { get; set; }

        public bool Activo { get; set; } = true;
        public int Orden { get; set; }
    }
}
