namespace TiendaVirtual.Dominio.Modelo.VentaXqm
{
    public class TarifaEnvio
    {
        public int TarifaEnvioId { get; set; }
        public int ZonaEnvioId { get; set; }
        public int MetodoEnvioId { get; set; }
        public decimal Precio { get; set; }
        public int? TiempoEstimadoDias { get; set; }
        public bool Activa { get; set; } = true;

        public virtual ZonaEnvio ZonaEnvio { get; set; } = null!;
        public virtual MetodoEnvio MetodoEnvio { get; set; } = null!;
    }
}
