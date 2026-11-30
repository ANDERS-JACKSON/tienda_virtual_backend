namespace TiendaVirtual.Intercambio.Dto.ConfiguracionXqm
{
    public class ActualizarAvisoBannerDto
    {
        public string Texto { get; set; } = null!;
        public bool Activo { get; set; }
        public int Orden { get; set; }
    }
}
