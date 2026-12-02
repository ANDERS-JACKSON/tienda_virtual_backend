namespace TiendaVirtual.Intercambio.Dto.Sistema
{
    /// <summary>Tipo de documento de identidad con metadatos para validación en UI.</summary>
    public class TipoDocumentoIdentidadDto
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Etiqueta { get; set; } = string.Empty;
        /// <summary>Longitud máxima (igual a la mínima si es fija).</summary>
        public int LongitudDocumento { get; set; }
        public int LongitudMinima { get; set; }
        /// <summary>true: admite letras (pasaporte).</summary>
        public bool Alfanumerico { get; set; }
    }
}
