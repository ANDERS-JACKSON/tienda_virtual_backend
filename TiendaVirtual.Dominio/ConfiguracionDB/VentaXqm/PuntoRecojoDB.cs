using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TiendaVirtual.Dominio.Modelo.VentaXqm;

namespace TiendaVirtual.Dominio.ConfiguracionDB.VentaXqm
{
    public class PuntoRecojoDB : IEntityTypeConfiguration<PuntoRecojo>
    {
        public void Configure(EntityTypeBuilder<PuntoRecojo> builder)
        {
            builder.ToTable("punto_recojo", "xqm_venta");
            builder.HasKey(e => e.PuntoRecojoId);
            builder.Property(e => e.PuntoRecojoId).HasColumnName("punto_recojo_id");
            builder.Property(e => e.Nombre).HasColumnName("nombre").HasMaxLength(150).IsRequired();
            builder.Property(e => e.UbigeoDepartamento).HasColumnName("ubigeo_departamento").HasMaxLength(2);
            builder.Property(e => e.UbigeoProvincia).HasColumnName("ubigeo_provincia").HasMaxLength(4);
            builder.Property(e => e.UbigeoDistrito).HasColumnName("ubigeo_distrito").HasMaxLength(6);
            builder.Property(e => e.Departamento).HasColumnName("departamento").HasMaxLength(100);
            builder.Property(e => e.Provincia).HasColumnName("provincia").HasMaxLength(100);
            builder.Property(e => e.Distrito).HasColumnName("distrito").HasMaxLength(100);
            builder.Property(e => e.Direccion).HasColumnName("direccion").HasMaxLength(300).IsRequired();
            builder.Property(e => e.Referencia).HasColumnName("referencia").HasMaxLength(300);
            builder.Property(e => e.Horario).HasColumnName("horario").HasMaxLength(200);
            builder.Property(e => e.Telefono).HasColumnName("telefono").HasMaxLength(20);
            builder.Property(e => e.UrlMapa).HasColumnName("url_mapa").HasMaxLength(500);
            builder.Property(e => e.Activo).HasColumnName("activo");
            builder.Property(e => e.Orden).HasColumnName("orden");
            builder.Property(e => e.FechaCreacion).HasColumnName("fecha_creacion");
            builder.Property(e => e.FechaActualizacion).HasColumnName("fecha_actualizacion");
        }
    }
}
