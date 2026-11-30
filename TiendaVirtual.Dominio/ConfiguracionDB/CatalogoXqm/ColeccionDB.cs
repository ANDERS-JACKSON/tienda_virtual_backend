using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TiendaVirtual.Dominio.Modelo.CatalogoXqm;

namespace TiendaVirtual.Dominio.ConfiguracionDB.CatalogoXqm
{
    public class ColeccionDB : IEntityTypeConfiguration<Coleccion>
    {
        public void Configure(EntityTypeBuilder<Coleccion> builder)
        {
            builder.ToTable("coleccion", "xqm_catalogo");
            builder.HasKey(e => e.ColeccionId);
            builder.Property(e => e.ColeccionId).HasColumnName("coleccion_id");
            builder.Property(e => e.Nombre).HasColumnName("nombre").HasMaxLength(150).IsRequired();
            builder.Property(e => e.Slug).HasColumnName("slug").HasMaxLength(150).IsRequired();
            builder.Property(e => e.Descripcion).HasColumnName("descripcion").HasMaxLength(500);
            builder.Property(e => e.ImagenUrl).HasColumnName("imagen_url").HasMaxLength(500);
            builder.Property(e => e.Orden).HasColumnName("orden");
            builder.Property(e => e.Activa).HasColumnName("activa");
            builder.Property(e => e.MetaTitulo).HasColumnName("meta_titulo").HasMaxLength(160);
            builder.Property(e => e.MetaDescripcion).HasColumnName("meta_descripcion").HasMaxLength(300);
            builder.Property(e => e.FechaCreacion).HasColumnName("fecha_creacion");
            builder.HasIndex(e => e.Slug).IsUnique().HasDatabaseName("uq_coleccion_slug");
        }
    }

    public class ColeccionProductoDB : IEntityTypeConfiguration<ColeccionProducto>
    {
        public void Configure(EntityTypeBuilder<ColeccionProducto> builder)
        {
            builder.ToTable("coleccion_producto", "xqm_catalogo");
            builder.HasKey(e => new { e.ColeccionId, e.ProductoId });
            builder.Property(e => e.ColeccionId).HasColumnName("coleccion_id");
            builder.Property(e => e.ProductoId).HasColumnName("producto_id");
            builder.Property(e => e.Orden).HasColumnName("orden");

            builder.HasOne(e => e.Coleccion)
                .WithMany(c => c.Productos)
                .HasForeignKey(e => e.ColeccionId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(e => e.Producto)
                .WithMany()
                .HasForeignKey(e => e.ProductoId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
