using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TiendaVirtual.Dominio.Modelo.CatalogoXqm;

namespace TiendaVirtual.Dominio.ConfiguracionDB.CatalogoXqm
{
    public class AtributoDB : IEntityTypeConfiguration<Atributo>
    {
        public void Configure(EntityTypeBuilder<Atributo> builder)
        {
            builder.ToTable("atributo", "xqm_catalogo");
            builder.HasKey(e => e.AtributoId);
            builder.Property(e => e.AtributoId).HasColumnName("atributo_id");
            builder.Property(e => e.Nombre).HasColumnName("nombre").HasMaxLength(100).IsRequired();
            builder.Property(e => e.Slug).HasColumnName("slug").HasMaxLength(100).IsRequired();
            builder.Property(e => e.Tipo).HasColumnName("tipo").HasMaxLength(20).IsRequired();
            builder.Property(e => e.Nivel).HasColumnName("nivel").HasMaxLength(20).IsRequired();
            builder.Property(e => e.Orden).HasColumnName("orden");
            builder.Property(e => e.UsarEnFiltro).HasColumnName("usar_en_filtro");
            builder.Property(e => e.Activo).HasColumnName("activo");
            builder.HasIndex(e => e.Slug).IsUnique().HasDatabaseName("uq_atributo_slug");
        }
    }

    public class AtributoValorDB : IEntityTypeConfiguration<AtributoValor>
    {
        public void Configure(EntityTypeBuilder<AtributoValor> builder)
        {
            builder.ToTable("atributo_valor", "xqm_catalogo");
            builder.HasKey(e => e.AtributoValorId);
            builder.Property(e => e.AtributoValorId).HasColumnName("atributo_valor_id");
            builder.Property(e => e.AtributoId).HasColumnName("atributo_id");
            builder.Property(e => e.Valor).HasColumnName("valor").HasMaxLength(120).IsRequired();
            builder.Property(e => e.Slug).HasColumnName("slug").HasMaxLength(120).IsRequired();
            builder.Property(e => e.CodigoHex).HasColumnName("codigo_hex").HasMaxLength(7);
            builder.Property(e => e.Activo).HasColumnName("activo");
            builder.Property(e => e.Orden).HasColumnName("orden");
            builder.HasOne(e => e.Atributo).WithMany(a => a.Valores).HasForeignKey(e => e.AtributoId).OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class CategoriaAtributoDB : IEntityTypeConfiguration<CategoriaAtributo>
    {
        public void Configure(EntityTypeBuilder<CategoriaAtributo> builder)
        {
            builder.ToTable("categoria_atributo", "xqm_catalogo");
            builder.HasKey(e => new { e.CategoriaId, e.AtributoId });
            builder.Property(e => e.CategoriaId).HasColumnName("categoria_id");
            builder.Property(e => e.AtributoId).HasColumnName("atributo_id");
            builder.HasOne(e => e.Categoria).WithMany(c => c.AtributosFiltro).HasForeignKey(e => e.CategoriaId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(e => e.Atributo).WithMany(a => a.Categorias).HasForeignKey(e => e.AtributoId).OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class ProductoAtributoValorDB : IEntityTypeConfiguration<ProductoAtributoValor>
    {
        public void Configure(EntityTypeBuilder<ProductoAtributoValor> builder)
        {
            builder.ToTable("producto_atributo_valor", "xqm_catalogo");
            builder.HasKey(e => new { e.ProductoId, e.AtributoValorId });
            builder.Property(e => e.ProductoId).HasColumnName("producto_id");
            builder.Property(e => e.AtributoValorId).HasColumnName("atributo_valor_id");
            builder.HasOne(e => e.Producto).WithMany(p => p.AtributosValor).HasForeignKey(e => e.ProductoId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(e => e.AtributoValor).WithMany(v => v.Productos).HasForeignKey(e => e.AtributoValorId).OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class VarianteAtributoValorDB : IEntityTypeConfiguration<VarianteAtributoValor>
    {
        public void Configure(EntityTypeBuilder<VarianteAtributoValor> builder)
        {
            builder.ToTable("variante_atributo_valor", "xqm_catalogo");
            builder.HasKey(e => new { e.VarianteId, e.AtributoValorId });
            builder.Property(e => e.VarianteId).HasColumnName("variante_id");
            builder.Property(e => e.AtributoValorId).HasColumnName("atributo_valor_id");
            builder.HasOne(e => e.Variante).WithMany(v => v.AtributosValor).HasForeignKey(e => e.VarianteId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(e => e.AtributoValor).WithMany(v => v.Variantes).HasForeignKey(e => e.AtributoValorId).OnDelete(DeleteBehavior.Cascade);
        }
    }
}
