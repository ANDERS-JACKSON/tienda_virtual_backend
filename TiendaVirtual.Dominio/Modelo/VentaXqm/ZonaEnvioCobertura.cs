namespace TiendaVirtual.Dominio.Modelo.VentaXqm
{
    public class ZonaEnvioCobertura
    {
        public int ZonaEnvioCoberturaId { get; set; }
        public int ZonaEnvioId { get; set; }
        public string? DepartamentoCodigo { get; set; }
        public string? ProvinciaCodigo { get; set; }
        public string? DistritoCodigo { get; set; }

        public virtual ZonaEnvio ZonaEnvio { get; set; } = null!;
    }
}
