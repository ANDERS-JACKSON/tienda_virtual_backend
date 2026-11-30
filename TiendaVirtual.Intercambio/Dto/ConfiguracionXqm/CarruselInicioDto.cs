namespace TiendaVirtual.Intercambio.Dto.ConfiguracionXqm
{
    public class CarruselInicioDto
    {
        public int CarruselInicioId { get; set; }
        public string ImagenUrl { get; set; } = null!;
        public string? Titulo { get; set; }
        public string? Subtitulo { get; set; }
        public string? EnlaceUrl { get; set; }
        public string? TextoBoton { get; set; }
        public bool SoloImagen { get; set; }
        public string? ImagenMovilUrl { get; set; }
        public string? TextoAlt { get; set; }
        public string? TextoBotonSecundario { get; set; }
        public string? EnlaceSecundarioUrl { get; set; }
        public string PosicionContenido { get; set; } = "centro";
        public string ColorTexto { get; set; } = "claro";
        public bool MostrarDegradado { get; set; } = true;
        public int Orden { get; set; }
    }

    public class CarruselInicioAdminDto : CarruselInicioDto
    {
        public bool Activo { get; set; }
    }

    public class CrearCarruselInicioDto
    {
        public string ImagenUrl { get; set; } = null!;
        public string? Titulo { get; set; }
        public string? Subtitulo { get; set; }
        public string? EnlaceUrl { get; set; }
        public string? TextoBoton { get; set; }
        public bool SoloImagen { get; set; }
        public string? ImagenMovilUrl { get; set; }
        public string? TextoAlt { get; set; }
        public string? TextoBotonSecundario { get; set; }
        public string? EnlaceSecundarioUrl { get; set; }
        public string? PosicionContenido { get; set; }
        public string? ColorTexto { get; set; }
        public bool MostrarDegradado { get; set; } = true;
        public bool Activo { get; set; } = true;
        public int? Orden { get; set; }
    }

    public class ActualizarCarruselInicioDto
    {
        public string ImagenUrl { get; set; } = null!;
        public string? Titulo { get; set; }
        public string? Subtitulo { get; set; }
        public string? EnlaceUrl { get; set; }
        public string? TextoBoton { get; set; }
        public bool SoloImagen { get; set; }
        public string? ImagenMovilUrl { get; set; }
        public string? TextoAlt { get; set; }
        public string? TextoBotonSecundario { get; set; }
        public string? EnlaceSecundarioUrl { get; set; }
        public string? PosicionContenido { get; set; }
        public string? ColorTexto { get; set; }
        public bool MostrarDegradado { get; set; } = true;
        public bool Activo { get; set; }
        public int Orden { get; set; }
    }
}
