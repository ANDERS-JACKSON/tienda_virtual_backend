using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TiendaVirtual.Dominio.Modelo.VentaXqm;

namespace TiendaVirtual.Dominio.ConfiguracionDB.VentaXqm
{
    public class ZonaEnvioDB : IEntityTypeConfiguration<ZonaEnvio>
    {
        public void Configure(EntityTypeBuilder<ZonaEnvio> builder)
        {
            builder.ToTable("zona_envio", "xqm_venta");
            builder.HasKey(e => e.ZonaEnvioId);
            builder.Property(e => e.ZonaEnvioId).HasColumnName("zona_envio_id");
            builder.Property(e => e.Nombre).HasColumnName("nombre").HasMaxLength(150).IsRequired();
            builder.Property(e => e.Descripcion).HasColumnName("descripcion").HasMaxLength(400);
            builder.Property(e => e.Orden).HasColumnName("orden");
            builder.Property(e => e.Activa).HasColumnName("activa");
        }
    }

    public class ZonaEnvioCoberturaDB : IEntityTypeConfiguration<ZonaEnvioCobertura>
    {
        public void Configure(EntityTypeBuilder<ZonaEnvioCobertura> builder)
        {
            builder.ToTable("zona_envio_cobertura", "xqm_venta");
            builder.HasKey(e => e.ZonaEnvioCoberturaId);
            builder.Property(e => e.ZonaEnvioCoberturaId).HasColumnName("zona_envio_cobertura_id");
            builder.Property(e => e.ZonaEnvioId).HasColumnName("zona_envio_id");
            builder.Property(e => e.DepartamentoCodigo).HasColumnName("departamento_codigo").HasMaxLength(2);
            builder.Property(e => e.ProvinciaCodigo).HasColumnName("provincia_codigo").HasMaxLength(4);
            builder.Property(e => e.DistritoCodigo).HasColumnName("distrito_codigo").HasMaxLength(6);
            builder.HasOne(e => e.ZonaEnvio).WithMany(z => z.Coberturas).HasForeignKey(e => e.ZonaEnvioId).OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class TarifaEnvioDB : IEntityTypeConfiguration<TarifaEnvio>
    {
        public void Configure(EntityTypeBuilder<TarifaEnvio> builder)
        {
            builder.ToTable("tarifa_envio", "xqm_venta");
            builder.HasKey(e => e.TarifaEnvioId);
            builder.Property(e => e.TarifaEnvioId).HasColumnName("tarifa_envio_id");
            builder.Property(e => e.ZonaEnvioId).HasColumnName("zona_envio_id");
            builder.Property(e => e.MetodoEnvioId).HasColumnName("metodo_envio_id");
            builder.Property(e => e.Precio).HasColumnName("precio").HasColumnType("numeric(10,2)");
            builder.Property(e => e.TiempoEstimadoDias).HasColumnName("tiempo_estimado_dias");
            builder.Property(e => e.Activa).HasColumnName("activa");
            builder.HasOne(e => e.ZonaEnvio).WithMany(z => z.Tarifas).HasForeignKey(e => e.ZonaEnvioId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(e => e.MetodoEnvio).WithMany(m => m.Tarifas).HasForeignKey(e => e.MetodoEnvioId).OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(e => new { e.ZonaEnvioId, e.MetodoEnvioId }).IsUnique().HasDatabaseName("uq_tarifa_zona_metodo");
        }
    }
}
