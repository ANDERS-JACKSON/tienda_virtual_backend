using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TiendaVirtual.Dominio.Modelo.ConfiguracionXqm;

namespace TiendaVirtual.Dominio.ConfiguracionDB.ConfiguracionXqm
{
    public class PreguntaFrecuenteDB : IEntityTypeConfiguration<PreguntaFrecuente>
    {
        public void Configure(EntityTypeBuilder<PreguntaFrecuente> builder)
        {
            builder.ToTable("pregunta_frecuente", "xqm_configuracion");
            builder.HasKey(e => e.PreguntaFrecuenteId);
            builder.Property(e => e.PreguntaFrecuenteId).HasColumnName("pregunta_frecuente_id");
            builder.Property(e => e.Categoria).HasColumnName("categoria").HasMaxLength(100);
            builder.Property(e => e.Pregunta).HasColumnName("pregunta").HasMaxLength(300).IsRequired();
            builder.Property(e => e.Respuesta).HasColumnName("respuesta").IsRequired();
            builder.Property(e => e.Orden).HasColumnName("orden");
            builder.Property(e => e.Activo).HasColumnName("activo");
            builder.Property(e => e.FechaCreacion).HasColumnName("fecha_creacion");
            builder.Property(e => e.FechaActualizacion).HasColumnName("fecha_actualizacion");
        }
    }
}
