using System.ComponentModel.DataAnnotations;

namespace TiendaVirtual.Intercambio.Dto.CatalogoXqm
{
    public class AtributoValorDto
    {
        public int AtributoValorId { get; set; }
        public string Valor { get; set; } = null!;
        public string Slug { get; set; } = null!;
        public string? CodigoHex { get; set; }
        public bool Activo { get; set; }
        public int Orden { get; set; }
    }

    public class AtributoDto
    {
        public int AtributoId { get; set; }
        public string Nombre { get; set; } = null!;
        public string Slug { get; set; } = null!;
        public string Tipo { get; set; } = null!;
        public string Nivel { get; set; } = null!;
        public int Orden { get; set; }
        public bool UsarEnFiltro { get; set; }
        public bool Activo { get; set; }
        public bool EnUso { get; set; }
        public List<AtributoValorDto> Valores { get; set; } = new();
    }

    public class GuardarAtributoValorDto
    {
        public int? AtributoValorId { get; set; }

        [Required, MaxLength(120)]
        public string Valor { get; set; } = null!;

        [MaxLength(120)]
        public string? Slug { get; set; }

        [MaxLength(7)]
        public string? CodigoHex { get; set; }

        public bool Activo { get; set; } = true;
        public int Orden { get; set; }
    }

    public class GuardarAtributoDto
    {
        [Required, MaxLength(100)]
        public string Nombre { get; set; } = null!;

        [MaxLength(100)]
        public string? Slug { get; set; }

        [MaxLength(20)]
        public string Tipo { get; set; } = "texto";

        [MaxLength(20)]
        public string Nivel { get; set; } = "variante";

        public int Orden { get; set; }
        public bool UsarEnFiltro { get; set; } = true;
        public bool Activo { get; set; } = true;
        public List<GuardarAtributoValorDto> Valores { get; set; } = new();
    }
}
