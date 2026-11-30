using System.ComponentModel.DataAnnotations;

namespace TiendaVirtual.Dominio.Modelo.VentaXqm
{
    public class ZonaEnvio
    {
        public int ZonaEnvioId { get; set; }

        [Required]
        public string Nombre { get; set; } = null!;

        public string? Descripcion { get; set; }
        public int Orden { get; set; }
        public bool Activa { get; set; } = true;

        public virtual ICollection<ZonaEnvioCobertura> Coberturas { get; set; } = new List<ZonaEnvioCobertura>();
        public virtual ICollection<TarifaEnvio> Tarifas { get; set; } = new List<TarifaEnvio>();
    }
}
