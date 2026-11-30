using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TiendaVirtual.Dominio.Modelo.ConfiguracionXqm;

namespace TiendaVirtual.Dominio.ConfiguracionDB.ConfiguracionXqm
{
    public class MenuItemDB : IEntityTypeConfiguration<MenuItem>
    {
        public void Configure(EntityTypeBuilder<MenuItem> builder)
        {
            builder.ToTable("menu_item", "xqm_configuracion");
            builder.HasKey(e => e.MenuItemId);
            builder.Property(e => e.MenuItemId).HasColumnName("menu_item_id");
            builder.Property(e => e.Titulo).HasColumnName("titulo").HasMaxLength(100).IsRequired();
            builder.Property(e => e.TipoDestino).HasColumnName("tipo_destino").HasMaxLength(12).IsRequired();
            builder.Property(e => e.CategoriaId).HasColumnName("categoria_id");
            builder.Property(e => e.PaginaId).HasColumnName("pagina_id");
            builder.Property(e => e.Url).HasColumnName("url").HasMaxLength(500);
            builder.Property(e => e.Destacado).HasColumnName("destacado");
            builder.Property(e => e.AbrirNuevaPestana).HasColumnName("abrir_nueva_pestana");
            builder.Property(e => e.Orden).HasColumnName("orden");
            builder.Property(e => e.Activo).HasColumnName("activo");
            builder.Property(e => e.FechaCreacion).HasColumnName("fecha_creacion");
            builder.Property(e => e.FechaActualizacion).HasColumnName("fecha_actualizacion");

            builder.HasOne(e => e.Pagina)
                .WithMany()
                .HasForeignKey(e => e.PaginaId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
