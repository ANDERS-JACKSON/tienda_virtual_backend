namespace TiendaVirtual.Intercambio.Dto.Sistema
{
    public class ArchivoGuardadoDto
    {
        /// <summary>
        /// Ruta relativa sin dominio. Imágenes públicas: productos/{id} (sin extensión).
        /// PDF: patrones/{id}.pdf. Privados: privado/kyc/{id}.jpg.
        /// </summary>
        public string Ruta { get; set; } = string.Empty;

        public int Ancho { get; set; }
        public int Alto { get; set; }
    }
}
