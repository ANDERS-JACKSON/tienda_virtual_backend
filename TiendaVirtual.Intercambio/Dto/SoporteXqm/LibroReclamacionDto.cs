using System.ComponentModel.DataAnnotations;

namespace TiendaVirtual.Intercambio.Dto.SoporteXqm
{
    public class RegistrarLibroReclamacionDto
    {
        [Required, MaxLength(10)]
        public string Tipo { get; set; } = null!;

        [Required, MaxLength(200)]
        public string NombreConsumidor { get; set; } = null!;

        [Required, MaxLength(10)]
        public string TipoDocumento { get; set; } = null!;

        [Required, MaxLength(20)]
        public string NumeroDocumento { get; set; } = null!;

        [Required, MaxLength(300)]
        public string Domicilio { get; set; } = null!;

        [Required, EmailAddress, MaxLength(255)]
        public string Correo { get; set; } = null!;

        [MaxLength(20)]
        public string? Telefono { get; set; }

        public bool EsMenorDeEdad { get; set; }

        [MaxLength(200)]
        public string? NombreApoderado { get; set; }

        [Required, MaxLength(10)]
        public string BienContratado { get; set; } = null!;

        [Required, MaxLength(500)]
        public string DescripcionBien { get; set; } = null!;

        public decimal? MontoReclamado { get; set; }

        [MaxLength(20)]
        public string? NumeroOrden { get; set; }

        [Required, MaxLength(5000)]
        public string Detalle { get; set; } = null!;

        [Required, MaxLength(3000)]
        public string PedidoConsumidor { get; set; } = null!;

        public bool Acepta { get; set; }
    }

    public class ConstanciaLibroDto
    {
        public string Numero { get; set; } = null!;
        public DateTime Fecha { get; set; }
        public DateTime FechaLimiteRespuesta { get; set; }
        public bool ConstanciaEnviada { get; set; }
    }
}

namespace TiendaVirtual.Intercambio.Dto.SoporteXqm
{
    /// <summary>Fila del listado del Libro de Reclamaciones (admin y vendedor).</summary>
    public class LibroReclamacionListadoDto
    {
        public Guid LibroReclamacionId { get; set; }
        public string Numero { get; set; } = null!;
        public string Tipo { get; set; } = null!;
        public string NombreConsumidor { get; set; } = null!;
        public string Correo { get; set; } = null!;
        public string Estado { get; set; } = null!;
        public DateTime Fecha { get; set; }
        public DateTime FechaLimiteRespuesta { get; set; }
        public bool Vencido { get; set; }
        public int DiasRestantes { get; set; }
        public string? NumeroOrden { get; set; }
        public string? NombreTienda { get; set; }
        public decimal? MontoReclamado { get; set; }
        public DateTime? FechaRespuesta { get; set; }
    }

    public class LibroReclamacionDetalleDto : LibroReclamacionListadoDto
    {
        public string TipoDocumento { get; set; } = null!;
        public string NumeroDocumento { get; set; } = null!;
        public string Domicilio { get; set; } = null!;
        public string? Telefono { get; set; }
        public bool EsMenorDeEdad { get; set; }
        public string? NombreApoderado { get; set; }
        public string BienContratado { get; set; } = null!;
        public string DescripcionBien { get; set; } = null!;
        public string Detalle { get; set; } = null!;
        public string PedidoConsumidor { get; set; } = null!;
        public DateTime? ConstanciaEnviadaEn { get; set; }
        public string? Respuesta { get; set; }
        public string? RespondidoPorNombre { get; set; }
        public DateTime? RespuestaEnviadaEn { get; set; }
        public Guid? OrdenId { get; set; }
        public int? VendedorId { get; set; }
    }

    public class ResponderLibroReclamacionDto
    {
        [Required, MaxLength(5000)]
        public string Respuesta { get; set; } = null!;
    }

    public class LibroReclamacionResumenDto
    {
        public int Pendientes { get; set; }
        public int Vencidos { get; set; }
        public int PorVencer { get; set; }
        public int Respondidos { get; set; }
        public int Total { get; set; }
    }
}
