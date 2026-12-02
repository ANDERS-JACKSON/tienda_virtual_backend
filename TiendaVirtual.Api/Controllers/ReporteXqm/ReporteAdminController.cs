using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TiendaVirtual.Dominio.Servicios.ReporteXqm;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.ReporteXqm;

namespace TiendaVirtual.Api.Controllers.ReporteXqm
{
    [ApiController]
    [Route("api/Reporte")]
    [Authorize(Roles = "ADMIN")]
    public class ReporteAdminController : ControllerBase
    {
        private readonly IReporteAdminServicio _servicio;

        public ReporteAdminController(IReporteAdminServicio servicio) => _servicio = servicio;

        [HttpGet("admin/totales")]
        public async Task<ActionResult<ResultadoOperacion<ReporteAdminTotalesDto>>> Totales()
        {
            var r = await _servicio.ObtenerTotalesDashboardAsync();
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("admin/dashboard")]
        public async Task<ActionResult<ResultadoOperacion<ReporteAdminDashboardDto>>> Dashboard(
            [FromQuery] int? anio = null,
            [FromQuery] int dias = 30)
        {
            var r = await _servicio.ObtenerDashboardAsync(anio, dias);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("admin/escritorio")]
        public async Task<ActionResult<ResultadoOperacion<ReporteEscritorioDto>>> Escritorio(
            [FromQuery] string? filtro = "mes")
        {
            var r = await _servicio.EscritorioAsync(filtro);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("admin/ventas")]
        public async Task<ActionResult<ResultadoOperacion<ReporteVentasPeriodoDto>>> Ventas(
            [FromQuery] int anio = 0, [FromQuery] int mes = 0)
        {
            var r = await _servicio.VentasAsync(anio, mes);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("admin/clientes")]
        public async Task<ActionResult<ResultadoOperacion<ReporteClientesPeriodoDto>>> Clientes(
            [FromQuery] int anio = 0, [FromQuery] int mes = 0)
        {
            var r = await _servicio.ClientesAsync(anio, mes);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("admin/productos")]
        public async Task<ActionResult<ResultadoOperacion<ReporteProductosPeriodoDto>>> Productos(
            [FromQuery] int anio = 0, [FromQuery] int mes = 0)
        {
            var r = await _servicio.ProductosAsync(anio, mes);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("admin/categorias-tiendas")]
        public async Task<ActionResult<ResultadoOperacion<ReporteCategoriasTiendasDto>>> CategoriasTiendas(
            [FromQuery] int anio = 0, [FromQuery] int mes = 0)
        {
            var r = await _servicio.CategoriasTiendasAsync(anio, mes);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("admin/liquidacion-tiendas")]
        public async Task<ActionResult<ResultadoOperacion<ReporteLiquidacionTiendasDto>>> LiquidacionTiendas(
            [FromQuery] int anio = 0, [FromQuery] int mes = 0)
        {
            var r = await _servicio.LiquidacionTiendasAsync(anio, mes);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("admin/envios")]
        public async Task<ActionResult<ResultadoOperacion<ReporteEnviosPeriodoDto>>> Envios(
            [FromQuery] int anio = 0, [FromQuery] int mes = 0)
        {
            var r = await _servicio.EnviosAsync(anio, mes);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("admin/cupones")]
        public async Task<ActionResult<ResultadoOperacion<ReporteCuponesPeriodoDto>>> Cupones(
            [FromQuery] int anio = 0, [FromQuery] int mes = 0)
        {
            var r = await _servicio.CuponesAsync(anio, mes);
            return r.Exito ? Ok(r) : BadRequest(r);
        }

        [HttpGet("admin/inventario")]
        public async Task<ActionResult<ResultadoOperacion<ReporteInventarioPeriodoDto>>> Inventario(
            [FromQuery] int anio = 0,
            [FromQuery] int mes = 0,
            [FromQuery] int pagina = 1,
            [FromQuery] int tamanioPagina = 20,
            [FromQuery] string? busqueda = null)
        {
            var r = await _servicio.InventarioAsync(anio, mes, pagina, tamanioPagina, busqueda);
            return r.Exito ? Ok(r) : BadRequest(r);
        }
    }
}
