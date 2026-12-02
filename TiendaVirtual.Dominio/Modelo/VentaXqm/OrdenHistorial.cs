namespace TiendaVirtual.Dominio.Modelo.VentaXqm
{
    /// <summary>
    /// Hito de la línea de tiempo de un pedido (cliente, vendedor y admin la ven).
    /// Cada cambio de estado de la orden o de una suborden deja un registro.
    /// </summary>
    public class OrdenHistorial
    {
        public long OrdenHistorialId { get; set; }
        public Guid OrdenId { get; set; }
        /// <summary>Null = hito de todo el pedido; con valor = hito de una tienda.</summary>
        public Guid? SubordenId { get; set; }
        /// <summary>Descripción del estado (PAGADA, EN_CAMINO, ...).</summary>
        public string Estado { get; set; } = null!;
        public string Titulo { get; set; } = null!;
        public string? Detalle { get; set; }
        /// <summary>SISTEMA | CLIENTE | VENDEDOR | ADMIN | PASARELA.</summary>
        public string Actor { get; set; } = ActoresHistorial.Sistema;
        public Guid? UsuarioId { get; set; }
        public DateTime Fecha { get; set; }

        public virtual Orden Orden { get; set; } = null!;
        public virtual Suborden? Suborden { get; set; }
    }

    public static class ActoresHistorial
    {
        public const string Sistema = "SISTEMA";
        public const string Cliente = "CLIENTE";
        public const string Vendedor = "VENDEDOR";
        public const string Admin = "ADMIN";
        public const string Pasarela = "PASARELA";
    }
}
