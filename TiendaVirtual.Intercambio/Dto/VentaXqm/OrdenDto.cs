using System;
using System.Collections.Generic;
using TiendaVirtual.Intercambio.Dto.SeguridadXqm;
using TiendaVirtual.Intercambio.Dto.Sistema;

namespace TiendaVirtual.Intercambio.Dto.VentaXqm
{
    /// <summary>
    /// Snapshot de la dirección al momento de la orden (deserializa el jsonb).
    /// </summary>
    public class DireccionSnapshotDto
    {
        public string? Etiqueta { get; set; }
        public string NombreReceptor { get; set; } = string.Empty;
        /// <summary>DNI (u otro documento) del receptor; requerido por Shalom u otras agencias.</summary>
        public string? DniReceptor { get; set; }
        public string? Telefono { get; set; }
        public string Departamento { get; set; } = string.Empty;
        public string Provincia { get; set; } = string.Empty;
        public string Distrito { get; set; } = string.Empty;
        public string Direccion { get; set; } = string.Empty;
        public string? Referencia { get; set; }
        public string? CodigoPostal { get; set; }
        /// <summary>domicilio o recojo.</summary>
        public string? ModalidadEntrega { get; set; }
        public string? PuntoRecojoNombre { get; set; }
        public string? HorarioRecojo { get; set; }
        public string? HorarioNota { get; set; }
    }

    public class OrdenDto
    {
        public Guid OrdenId { get; set; }
        public string NumeroOrden { get; set; } = null!;
        public Guid ClienteId { get; set; }
        public string CorreoCliente { get; set; } = null!;
        public string? TelefonoCliente { get; set; }
        public DireccionSnapshotDto DireccionEnvio { get; set; } = new();
        public decimal Subtotal { get; set; }
        public decimal TotalEnvio { get; set; }
        public decimal TotalDescuento { get; set; }
        public decimal DescuentoCupon { get; set; }
        public string? CodigoCupon { get; set; }
        public decimal Total { get; set; }
        public EnumeracionDto Estado { get; set; } = null!;
        public DateTime Fecha { get; set; }
        public string? Notas { get; set; }
        public string? MotivoCancelacion { get; set; }
        public string? ModalidadEntrega { get; set; }
        /// <summary>Nombre del comprador (el dueño del pedido o la vista admin).</summary>
        public string? NombreCliente { get; set; }
        /// <summary>Solo en la vista admin.</summary>
        public string? DocumentoCliente { get; set; }
        public string? MetodoPago { get; set; }
        public string? ProveedorPago { get; set; }
        public List<SubordenDto> Subordenes { get; set; } = new();
        public List<OrdenHistorialDto> Historial { get; set; } = new();
    }

    /// <summary>Hito de la línea de tiempo del pedido.</summary>
    public class OrdenHistorialDto
    {
        public DateTime Fecha { get; set; }
        public string Estado { get; set; } = null!;
        public string Titulo { get; set; } = null!;
        public string? Detalle { get; set; }
        public string Actor { get; set; } = null!;
        public Guid? SubordenId { get; set; }
        public string? NumeroSuborden { get; set; }
    }
}
