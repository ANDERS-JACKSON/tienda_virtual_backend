using TiendaVirtual.Intercambio.Dto.Sistema;

namespace TiendaVirtual.Intercambio.Dto.VentaXqm
{
    public class OrdenAdminListadoDto
    {
        public Guid OrdenId { get; set; }
        public string NumeroOrden { get; set; } = null!;
        public string CorreoCliente { get; set; } = null!;
        public string? TelefonoCliente { get; set; }
        public string NombreCliente { get; set; } = null!;
        public decimal Subtotal { get; set; }
        public decimal Total { get; set; }
        public EnumeracionDto Estado { get; set; } = null!;
        public int CantidadSubordenes { get; set; }
        /// <summary>Nombres de las tiendas involucradas (multitienda).</summary>
        public List<string> Tiendas { get; set; } = new();
        /// <summary>Unidades totales del pedido.</summary>
        public int CantidadItems { get; set; }
        public string ModalidadEntrega { get; set; } = "domicilio";
        public string? PuntoRecojoNombre { get; set; }
        public string? CodigoCupon { get; set; }
        public decimal DescuentoCupon { get; set; }
        public DateTime FechaCreacion { get; set; }
    }

    public class OrdenAdminResumenDto
    {
        public int TotalOrdenesHoy { get; set; }
        public int TotalOrdenesMes { get; set; }
        public int PendientesPago { get; set; }
        public int PorDespachar { get; set; }
        public int EnCamino { get; set; }
        public int EnDisputa { get; set; }
        public decimal VentasMes { get; set; }
    }

    public class CancelarOrdenAdminDto
    {
        public string Motivo { get; set; } = null!;
    }
}
