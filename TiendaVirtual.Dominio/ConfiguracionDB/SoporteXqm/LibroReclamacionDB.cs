using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TiendaVirtual.Dominio.Modelo.SoporteXqm;

namespace TiendaVirtual.Dominio.ConfiguracionDB.SoporteXqm
{
    public class LibroReclamacionDB : IEntityTypeConfiguration<LibroReclamacion>
    {
        public void Configure(EntityTypeBuilder<LibroReclamacion> builder)
        {
            builder.ToTable("libro_reclamacion", "xqm_soporte");
            builder.HasKey(e => e.LibroReclamacionId);
            builder.Property(e => e.LibroReclamacionId).HasColumnName("libro_reclamacion_id");
            builder.Property(e => e.Numero).HasColumnName("numero").HasMaxLength(20).IsRequired();
            builder.Property(e => e.Tipo).HasColumnName("tipo").HasMaxLength(10).IsRequired();
            builder.Property(e => e.NombreConsumidor).HasColumnName("nombre_consumidor").HasMaxLength(200).IsRequired();
            builder.Property(e => e.TipoDocumento).HasColumnName("tipo_documento").HasMaxLength(10).IsRequired();
            builder.Property(e => e.NumeroDocumento).HasColumnName("numero_documento").HasMaxLength(20).IsRequired();
            builder.Property(e => e.Domicilio).HasColumnName("domicilio").HasMaxLength(300).IsRequired();
            builder.Property(e => e.Correo).HasColumnName("correo").HasMaxLength(255).IsRequired();
            builder.Property(e => e.Telefono).HasColumnName("telefono").HasMaxLength(20);
            builder.Property(e => e.EsMenorDeEdad).HasColumnName("es_menor_de_edad");
            builder.Property(e => e.NombreApoderado).HasColumnName("nombre_apoderado").HasMaxLength(200);
            builder.Property(e => e.BienContratado).HasColumnName("bien_contratado").HasMaxLength(10).IsRequired();
            builder.Property(e => e.DescripcionBien).HasColumnName("descripcion_bien").HasMaxLength(500).IsRequired();
            builder.Property(e => e.MontoReclamado).HasColumnName("monto_reclamado").HasColumnType("numeric(10,2)");
            builder.Property(e => e.NumeroOrden).HasColumnName("numero_orden").HasMaxLength(20);
            builder.Property(e => e.Detalle).HasColumnName("detalle").IsRequired();
            builder.Property(e => e.PedidoConsumidor).HasColumnName("pedido_consumidor").IsRequired();
            builder.Property(e => e.Estado).HasColumnName("estado").HasMaxLength(12).IsRequired();
            builder.Property(e => e.Fecha).HasColumnName("fecha");
            builder.Property(e => e.FechaLimiteRespuesta).HasColumnName("fecha_limite_respuesta");
            builder.Property(e => e.ConstanciaEnviadaEn).HasColumnName("constancia_enviada_en");
            builder.Property(e => e.Respuesta).HasColumnName("respuesta");
            builder.Property(e => e.FechaRespuesta).HasColumnName("fecha_respuesta");
            builder.Property(e => e.RespondidoPor).HasColumnName("respondido_por");
            builder.Property(e => e.RespuestaEnviadaEn).HasColumnName("respuesta_enviada_en");
            builder.Property(e => e.OrdenId).HasColumnName("orden_id");
            builder.Property(e => e.VendedorId).HasColumnName("vendedor_id");
            builder.Property(e => e.DireccionIp).HasColumnName("direccion_ip").HasMaxLength(45);
            builder.HasIndex(e => e.Numero).IsUnique().HasDatabaseName("uq_libro_reclamacion_numero");
        }
    }
}
