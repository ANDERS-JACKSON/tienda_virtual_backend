using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Modelo.CatalogoXqm;
using TiendaVirtual.Dominio.Utilidad;
using TiendaVirtual.Intercambio.Dto.CatalogoXqm;
using TiendaVirtual.Intercambio.Dto.Sistema;

namespace TiendaVirtual.Dominio.Extensiones.CatalogoXqm
{
    public static class ProductoExtension
    {
        /// <summary>
        /// Variante que se muestra por defecto en catálogo y detalle: la más barata activa.
        /// El listado usa "Desde" + este precio cuando hay varias opciones.
        /// </summary>
        public static VarianteProducto? ObtenerVariantePorDefecto(this Producto p)
        {
            if (p?.Variantes == null) return null;
            return p.Variantes
                .Where(v => v.Activa)
                .OrderBy(v => v.Precio)
                .ThenBy(v => v.VarianteId)
                .FirstOrDefault();
        }

        /// <summary>
        /// Precio de referencia para catálogo: mínimo de variantes activas
        /// (o precio base si no hay SKUs).
        /// </summary>
        public static decimal ObtenerPrecioCatalogo(this Producto p)
        {
            return p.ObtenerPrecioMinimo();
        }

        /// <summary>Precio mínimo entre variantes activas (útil para "Desde S/…").</summary>
        public static decimal ObtenerPrecioMinimo(this Producto p)
        {
            if (p?.Variantes == null) return p?.PrecioBase ?? 0;
            var activas = p.Variantes.Where(v => v.Activa).ToList();
            if (activas.Count > 0) return activas.Min(v => v.Precio);
            return p.PrecioBase ?? 0;
        }

        /// <summary>Indica si el comprador debe elegir entre variantes (2+ activas o flag explícito).</summary>
        public static bool TieneVariantesComprables(this Producto p)
        {
            if (p == null) return false;
            var activas = p.Variantes?.Count(v => v.Activa) ?? 0;
            return p.TieneVariantes || activas > 1;
        }

        public static Producto ToEntidad(this ProductoDto dto)
        {
            if (dto == null)
                return null!;

            var producto = new Producto();

            producto.ProductoId = dto.ProductoId;
            producto.VendedorId = dto.VendedorId;
            producto.CategoriaId = dto.CategoriaId;
            producto.Nombre = dto.Nombre.Normalizar();
            producto.Slug = dto.Slug.Normalizar();
            producto.Descripcion = dto.Descripcion?.Normalizar_null();
            producto.DescripcionCorta = dto.DescripcionCorta?.Normalizar_null();
            producto.MetaTitulo = dto.MetaTitulo?.Normalizar_null();
            producto.MetaDescripcion = dto.MetaDescripcion?.Normalizar_null();
            producto.Material = dto.Material?.Normalizar_null();
            producto.Dimensiones = dto.Dimensiones?.Normalizar_null();
            producto.TieneVariantes = dto.TieneVariantes;
            producto.PrecioBase = dto.PrecioBase;
            producto.DiasElaboracion = dto.DiasElaboracion;
            producto.Estado = (TipoEstadoProducto)dto.Estado.Id;
            producto.Tipo = (TipoProducto)dto.Tipo.Id;
            producto.ArchivoPatronUrl = dto.ArchivoPatronUrl?.Normalizar_null();
            producto.Vistas = dto.Vistas;
            producto.Ventas = dto.Ventas;
            producto.CalificacionPromedio = dto.CalificacionPromedio;
            producto.TotalResenas = dto.TotalResenas;

            return producto;
        }

        /// <summary>
        /// DTO completo para la vista del vendedor. Requiere navegaciones cargadas:
        /// Categoria, Variantes(.Stock), Imagenes, Ofertas.
        /// </summary>
        public static ProductoDto ToDto(this Producto p)
        {
            if (p == null) return null!;
            var variantes = p.Variantes ?? new List<VarianteProducto>();
            var varianteDefecto = variantes.Where(v => v.Activa).OrderBy(v => v.VarianteId).FirstOrDefault();
            var ofertaVigente = PrecioOfertaUtil.Elegir(p.Ofertas, varianteDefecto?.VarianteId);

            return new ProductoDto
            {
                ProductoId = p.ProductoId,
                VendedorId = p.VendedorId,
                CategoriaId = p.CategoriaId,
                NombreCategoria = p.Categoria?.Nombre ?? string.Empty,
                Nombre = p.Nombre,
                Slug = p.Slug,
                Descripcion = p.Descripcion,
                DescripcionCorta = p.DescripcionCorta,
                MetaTitulo = p.MetaTitulo,
                MetaDescripcion = p.MetaDescripcion,
                Material = p.Material,
                Dimensiones = p.Dimensiones,
                TieneVariantes = p.TieneVariantes,
                PrecioBase = p.PrecioBase,
                DiasElaboracion = p.DiasElaboracion,
                Estado = new EnumeracionDto { Id = (int)p.Estado, Nombre = p.Estado.ToString() },
                Tipo = new EnumeracionDto { Id = (int)p.Tipo, Nombre = p.Tipo.ToString() },
                ArchivoPatronUrl = p.ArchivoPatronUrl,
                Vistas = p.Vistas,
                Ventas = p.Ventas,
                CalificacionPromedio = p.CalificacionPromedio,
                TotalResenas = p.TotalResenas,
                Variantes = variantes.Select(v => v.ToDto()).ToList(),
                Imagenes = p.Imagenes.OrderBy(i => i.Orden).Select(i => i.ToDto()).ToList(),
                OfertaVigente = ofertaVigente?.ToDto()
            };
        }
    }
}
