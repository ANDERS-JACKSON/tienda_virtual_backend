using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TiendaVirtual.Dominio.Modelo.ConfiguracionXqm;

namespace TiendaVirtual.Dominio.ConfiguracionDB.ConfiguracionXqm
{
    public class PaginaDB : IEntityTypeConfiguration<Pagina>
    {
        public void Configure(EntityTypeBuilder<Pagina> builder)
        {
            builder.ToTable("pagina", "xqm_configuracion");
            builder.HasKey(e => e.PaginaId);
            builder.Property(e => e.PaginaId).HasColumnName("pagina_id");
            builder.Property(e => e.Titulo).HasColumnName("titulo").HasMaxLength(150).IsRequired();
            builder.Property(e => e.Slug).HasColumnName("slug").HasMaxLength(150).IsRequired();
            builder.Property(e => e.Contenido).HasColumnName("contenido");
            builder.Property(e => e.MetaTitulo).HasColumnName("meta_titulo").HasMaxLength(160);
            builder.Property(e => e.MetaDescripcion).HasColumnName("meta_descripcion").HasMaxLength(300);
            builder.Property(e => e.MostrarFooter).HasColumnName("mostrar_footer");
            builder.Property(e => e.OrdenFooter).HasColumnName("orden_footer");
            builder.Property(e => e.Estado).HasColumnName("estado").HasMaxLength(12).IsRequired();
            builder.Property(e => e.FechaCreacion).HasColumnName("fecha_creacion");
            builder.Property(e => e.FechaActualizacion).HasColumnName("fecha_actualizacion");
            builder.HasIndex(e => e.Slug).IsUnique().HasDatabaseName("uq_pagina_slug");
        }
    }
}
