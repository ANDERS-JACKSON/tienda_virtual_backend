using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TiendaVirtual.Dominio.Modelo.VentaXqm;

namespace TiendaVirtual.Dominio.ConfiguracionDB.VentaXqm
{
    public class CorreoPedidoEnviadoDB : IEntityTypeConfiguration<CorreoPedidoEnviado>
    {
        public void Configure(EntityTypeBuilder<CorreoPedidoEnviado> builder)
        {
            builder.ToTable("correo_pedido_enviado", "xqm_venta");
            builder.HasKey(e => new { e.OrdenId, e.Plantilla, e.SubordenId });
            builder.Property(e => e.OrdenId).HasColumnName("orden_id").IsRequired();
            builder.Property(e => e.Plantilla).HasColumnName("plantilla").HasConversion<int>().IsRequired();
            builder.Property(e => e.SubordenId).HasColumnName("suborden_id").IsRequired();
            builder.Property(e => e.EnviadoEn).HasColumnName("enviado_en").IsRequired();

            builder.HasOne(e => e.Orden)
                .WithMany()
                .HasForeignKey(e => e.OrdenId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
