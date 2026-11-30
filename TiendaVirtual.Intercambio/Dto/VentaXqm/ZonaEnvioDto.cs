using System.ComponentModel.DataAnnotations;

namespace TiendaVirtual.Intercambio.Dto.VentaXqm
{
    public class TarifaEnvioPublicaDto
    {
        public int? ZonaEnvioId { get; set; }
        public string? ZonaNombre { get; set; }
        public int MetodoEnvioId { get; set; }
        public string MetodoNombre { get; set; } = null!;
        public decimal Precio { get; set; }
        public int? TiempoEstimadoDias { get; set; }
        public bool DesdeMontoBase { get; set; }
    }

    public class ZonaEnvioCoberturaDto
    {
        public int ZonaEnvioCoberturaId { get; set; }
        public string? DepartamentoCodigo { get; set; }
        public string? ProvinciaCodigo { get; set; }
        public string? DistritoCodigo { get; set; }
    }

    public class TarifaEnvioDto
    {
        public int TarifaEnvioId { get; set; }
        public int MetodoEnvioId { get; set; }
        public decimal Precio { get; set; }
        public int? TiempoEstimadoDias { get; set; }
        public bool Activa { get; set; }
    }

    public class ZonaEnvioDto
    {
        public int ZonaEnvioId { get; set; }
        public string Nombre { get; set; } = null!;
        public string? Descripcion { get; set; }
        public int Orden { get; set; }
        public bool Activa { get; set; }
        public List<ZonaEnvioCoberturaDto> Coberturas { get; set; } = new();
        public List<TarifaEnvioDto> Tarifas { get; set; } = new();
    }

    public class GuardarZonaEnvioCoberturaDto
    {
        [MaxLength(2)]
        public string? DepartamentoCodigo { get; set; }

        [MaxLength(4)]
        public string? ProvinciaCodigo { get; set; }

        [MaxLength(6)]
        public string? DistritoCodigo { get; set; }
    }

    public class GuardarTarifaEnvioDto
    {
        public int MetodoEnvioId { get; set; }
        public decimal Precio { get; set; }
        public int? TiempoEstimadoDias { get; set; }
        public bool Activa { get; set; } = true;
    }

    public class GuardarZonaEnvioDto
    {
        [Required, MaxLength(150)]
        public string Nombre { get; set; } = null!;

        [MaxLength(400)]
        public string? Descripcion { get; set; }

        public int Orden { get; set; }
        public bool Activa { get; set; } = true;
        public List<GuardarZonaEnvioCoberturaDto> Coberturas { get; set; } = new();
        public List<GuardarTarifaEnvioDto> Tarifas { get; set; } = new();
    }
}
