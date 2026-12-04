using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TiendaVirtual.Intercambio.Dto.CatalogoXqm
{
    public class FiltrosCatalogoDto
    {
        public int Pagina { get; set; } = 1;
        public int TamanioPagina { get; set; } = 12;

        public int? CategoriaId { get; set; }

        /// <summary>
        /// Varias categorías (OR). Cada id incluye sus subcategorías.
        /// Query: categoriaIds=1&amp;categoriaIds=2
        /// </summary>
        public List<int>? CategoriaIds { get; set; }

        public int? VendedorId { get; set; }

        /// <summary>Varias tiendas (OR). Query: vendedorIds=1&amp;vendedorIds=2</summary>
        public List<int>? VendedorIds { get; set; }

        /// <summary>Solo productos de esta colección curada.</summary>
        public int? ColeccionId { get; set; }

        /// <summary>
        /// Si true y no hay ColeccionId, solo productos que pertenecen a alguna colección activa.
        /// </summary>
        public bool? EnCualquierColeccion { get; set; }
        public string? Busqueda { get; set; }
        public decimal? PrecioMin { get; set; }
        public decimal? PrecioMax { get; set; }
        public int? TipoProducto { get; set; }    // 1=FISICO, 2=PATRON
        public bool? SoloConOferta { get; set; }

        /// <summary>
        /// Outlet: solo ofertas vigentes con porcentaje de descuento mayor o igual a este valor.
        /// </summary>
        public int? DescuentoMinimoPorcentaje { get; set; }

        /// <summary>
        /// Si true, solo productos con FechaPublicacion en los últimos N días (ver DiasNovedad).
        /// </summary>
        public bool? SoloNovedades { get; set; }

        /// <summary>Ventana de novedades en días (default 30). Solo aplica con SoloNovedades.</summary>
        public int? DiasNovedad { get; set; }

        /// <summary>
        /// "precio_asc", "precio_desc", "mas_vendidos",
        /// "mejor_calificados", "novedades", "relevancia"
        /// </summary>
        public string? OrdenarPor { get; set; }

        /// <summary>
        /// Filtros de atributo repetidos como "slug:valorSlug".
        /// Query: atributoFiltros=color:rojo&amp;atributoFiltros=talla:m
        /// Varios valores del mismo slug son OR; slugs distintos son AND.
        /// </summary>
        public List<string>? AtributoFiltros { get; set; }
    }
}
