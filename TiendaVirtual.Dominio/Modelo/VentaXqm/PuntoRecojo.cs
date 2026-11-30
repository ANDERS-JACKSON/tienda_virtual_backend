using System.ComponentModel.DataAnnotations;

namespace TiendaVirtual.Dominio.Modelo.VentaXqm
{
    public class PuntoRecojo
    {
        public int PuntoRecojoId { get; set; }

        [Required]
        public string Nombre { get; set; } = null!;

        public string? UbigeoDepartamento { get; set; }
        public string? UbigeoProvincia { get; set; }
        public string? UbigeoDistrito { get; set; }
        public string? Departamento { get; set; }
        public string? Provincia { get; set; }
        public string? Distrito { get; set; }

        [Required]
        public string Direccion { get; set; } = null!;

        public string? Referencia { get; set; }
        public string? Horario { get; set; }
        public string? Telefono { get; set; }
        public string? UrlMapa { get; set; }
        public bool Activo { get; set; } = true;
        public int Orden { get; set; }
        public DateTime FechaCreacion { get; set; }
        public DateTime FechaActualizacion { get; set; }
    }
}
