using System.ComponentModel.DataAnnotations;

namespace TiendaVirtual.Dominio.Modelo.ConfiguracionXqm
{
    public class CarruselInicio
    {
        public int CarruselInicioId { get; set; }

        [Required]
        public string ImagenUrl { get; set; } = null!;

        public const string PosicionIzquierda = "izquierda";
        public const string PosicionCentro = "centro";
        public const string PosicionDerecha = "derecha";
        public const string ColorClaro = "claro";
        public const string ColorOscuro = "oscuro";

        public string? Titulo { get; set; }
        public string? Subtitulo { get; set; }
        public string? EnlaceUrl { get; set; }
        public string? TextoBoton { get; set; }
        public bool SoloImagen { get; set; }
        public string? ImagenMovilUrl { get; set; }
        public string? TextoAlt { get; set; }
        public string? TextoBotonSecundario { get; set; }
        public string? EnlaceSecundarioUrl { get; set; }
        public string PosicionContenido { get; set; } = PosicionCentro;
        public string ColorTexto { get; set; } = ColorClaro;
        public bool MostrarDegradado { get; set; } = true;
        public bool Activo { get; set; }
        public int Orden { get; set; }
    }
}
