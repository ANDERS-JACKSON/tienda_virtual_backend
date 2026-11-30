using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TiendaVirtual.Dominio.Modelo.CatalogoXqm;

namespace TiendaVirtual.Dominio.ConfiguracionDB.CatalogoXqm
{
    public class OfertaVarianteDB : IEntityTypeConfiguration<OfertaVariante>
    {
        public void Configure(EntityTypeBuilder<OfertaVariante> builder)
        {
            builder.ToTable("oferta_variante", "xqm_catalogo");
            builder.HasKey(e => new { e.OfertaId, e.VarianteId });

            builder.Property(e => e.OfertaId).HasColumnName("oferta_id");
            builder.Property(e => e.VarianteId).HasColumnName("variante_id");

            builder.HasIndex(e => e.VarianteId).HasDatabaseName("idx_oferta_variante_variante");

            builder.HasOne(e => e.Oferta)
                .WithMany(o => o.VariantesEnlazadas)
                .HasForeignKey(e => e.OfertaId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_oferta_variante_oferta");

            builder.HasOne(e => e.Variante)
                .WithMany()
                .HasForeignKey(e => e.VarianteId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_oferta_variante_variante");
        }
    }
}
