using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TiendaVirtual.Dominio.Modelo.VentaXqm;

namespace TiendaVirtual.Dominio.ConfiguracionDB.VentaXqm
{
    public class OrdenHistorialDB : IEntityTypeConfiguration<OrdenHistorial>
    {
        public void Configure(EntityTypeBuilder<OrdenHistorial> builder)
        {
            builder.ToTable("orden_historial", "xqm_venta");
            builder.HasKey(e => e.OrdenHistorialId);
            builder.Property(e => e.OrdenHistorialId).HasColumnName("orden_historial_id").UseIdentityByDefaultColumn();
            builder.Property(e => e.OrdenId).HasColumnName("orden_id").IsRequired();
            builder.Property(e => e.SubordenId).HasColumnName("suborden_id");
            builder.Property(e => e.Estado).HasColumnName("estado").HasMaxLength(30).IsRequired();
            builder.Property(e => e.Titulo).HasColumnName("titulo").HasMaxLength(150).IsRequired();
            builder.Property(e => e.Detalle).HasColumnName("detalle").HasMaxLength(500);
            builder.Property(e => e.Actor).HasColumnName("actor").HasMaxLength(15).IsRequired();
            builder.Property(e => e.UsuarioId).HasColumnName("usuario_id");
            builder.Property(e => e.Fecha).HasColumnName("fecha").IsRequired();

            builder.HasIndex(e => new { e.OrdenId, e.Fecha }).HasDatabaseName("idx_orden_historial_orden");

            builder.HasOne(e => e.Orden)
                .WithMany(o => o.Historial)
                .HasForeignKey(e => e.OrdenId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(e => e.Suborden)
                .WithMany()
                .HasForeignKey(e => e.SubordenId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
