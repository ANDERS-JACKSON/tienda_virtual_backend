using System;
using System.Collections.Generic;
using System.Linq;
using TiendaVirtual.Dominio.Modelo.CatalogoXqm;

namespace TiendaVirtual.Dominio.Utilidad
{
    /// <summary>
    /// Cálculo unificado de precios con oferta.
    ///
    /// Regla de negocio:
    ///  - La oferta se aplica siempre por PORCENTAJE al precio de cada variante.
    ///  - Si la oferta solo tiene precio fijo (sin porcentaje) se usa como fallback
    ///    para productos SIN variantes reales (una sola variante activa).
    ///  - Cuando el producto tiene varias variantes con precios diferentes, el
    ///    porcentaje es la única forma coherente de aplicar el descuento.
    /// </summary>
    public static class PrecioOfertaUtil
    {
        public readonly struct PrecioCalculado
        {
            public decimal PrecioActual { get; init; }
            public decimal? PrecioOriginal { get; init; }
            public decimal? PorcentajeDescuento { get; init; }
            public bool TieneDescuento => PrecioOriginal.HasValue && PrecioOriginal > PrecioActual;
        }

        /// <summary>
        /// La oferta específica de la variante gana sobre la oferta general del producto.
        /// Si no hay específica vigente, usa la oferta general vigente más reciente.
        /// </summary>
        public static Oferta? Elegir(IEnumerable<Oferta>? ofertas, int? varianteId, DateTime? ahora = null)
        {
            if (ofertas == null) return null;
            var now = ahora ?? DateTime.UtcNow;
            var vigentes = ofertas.Where(o => o.Activa && o.FechaInicio <= now && o.FechaFin >= now);

            if (varianteId is int id)
            {
                var especifica = vigentes
                    .Where(o => EsDeVariante(o) && o.VariantesEnlazadas.Any(v => v.VarianteId == id))
                    .OrderByDescending(o => o.OfertaId)
                    .FirstOrDefault();
                if (especifica != null) return especifica;
            }

            return vigentes
                .Where(o => !EsDeVariante(o))
                .OrderByDescending(o => o.OfertaId)
                .FirstOrDefault();
        }

        public static bool EsDeVariante(Oferta oferta) =>
            string.Equals(oferta.Alcance, Oferta.AlcanceVariante, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Devuelve el precio final para una variante, aplicando la oferta vigente si corresponde.
        /// </summary>
        /// <param name="precioVariante">Precio actual de la variante.</param>
        /// <param name="oferta">Oferta vigente del producto (puede ser null).</param>
        /// <param name="usarPrecioFijoFallback">
        /// True cuando el producto NO tiene variantes reales; permite usar PrecioOferta como precio fijo.
        /// </param>
        public static PrecioCalculado Calcular(
            decimal precioVariante, Oferta? oferta, bool usarPrecioFijoFallback = false)
        {
            if (oferta == null || precioVariante <= 0 || !EsOfertaVigente(oferta))
            {
                return new PrecioCalculado
                {
                    PrecioActual = Math.Max(0, precioVariante),
                    PrecioOriginal = null,
                    PorcentajeDescuento = null
                };
            }

            if (oferta.PorcentajeDescuento is > 0 and <= 100)
            {
                var pct = oferta.PorcentajeDescuento.Value;
                var precioFinal = Math.Round(precioVariante * (1 - pct / 100m), 2, MidpointRounding.AwayFromZero);
                if (precioFinal < 0.01m) precioFinal = 0.01m;
                return new PrecioCalculado
                {
                    PrecioActual = precioFinal,
                    PrecioOriginal = precioVariante,
                    PorcentajeDescuento = pct
                };
            }

            if (usarPrecioFijoFallback && oferta.PrecioOferta is > 0
                && oferta.PrecioOferta.Value < precioVariante)
            {
                var precioFinal = oferta.PrecioOferta.Value;
                var pct = Math.Round((1 - precioFinal / precioVariante) * 100m, 2, MidpointRounding.AwayFromZero);
                return new PrecioCalculado
                {
                    PrecioActual = precioFinal,
                    PrecioOriginal = precioVariante,
                    PorcentajeDescuento = Math.Clamp(pct, 0, 99)
                };
            }

            return new PrecioCalculado
            {
                PrecioActual = precioVariante,
                PrecioOriginal = null,
                PorcentajeDescuento = null
            };
        }

        /// <summary>Chequeo defensivo: activa y dentro del rango de fechas.</summary>
        private static bool EsOfertaVigente(Oferta o)
        {
            if (!o.Activa) return false;
            var now = DateTime.UtcNow;
            return o.FechaInicio <= now && o.FechaFin >= now;
        }
    }
}
