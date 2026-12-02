using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TiendaVirtual.Dominio.Modelo.VentaXqm;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.VentaXqm;

namespace TiendaVirtual.Dominio.Servicios.VentaXqm.Implementacion
{
    public class ZonaEnvioServicio : IZonaEnvioServicio
    {
        private readonly TiendaVirtualDbContext _context;
        private readonly ILogger<ZonaEnvioServicio> _logger;

        public ZonaEnvioServicio(TiendaVirtualDbContext context, ILogger<ZonaEnvioServicio> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<ResultadoOperacion<TarifaEnvioPublicaDto>> ObtenerTarifaAsync(
            string? departamento, string? provincia, string? distrito, int metodoEnvioId)
        {
            try
            {
                var metodo = await _context.MetodosEnvio.AsNoTracking()
                    .FirstOrDefaultAsync(m => m.MetodoEnvioId == metodoEnvioId && m.Activo);
                if (metodo == null)
                    return ResultadoOperacion<TarifaEnvioPublicaDto>.SetError("Método de envío no encontrado.");

                var dep = NormalizarCodigo(departamento, 2);
                var zona = dep == null ? null : await ResolverZonaAsync(dep, NormalizarCodigo(provincia, 4), NormalizarCodigo(distrito, 6));

                if (zona != null)
                {
                    var tarifa = await _context.TarifasEnvio.AsNoTracking()
                        .Where(t => t.ZonaEnvioId == zona.ZonaEnvioId
                            && t.MetodoEnvioId == metodoEnvioId
                            && t.Activa)
                        .FirstOrDefaultAsync();
                    if (tarifa != null)
                    {
                        return ResultadoOperacion<TarifaEnvioPublicaDto>.SetExito(new TarifaEnvioPublicaDto
                        {
                            ZonaEnvioId = zona.ZonaEnvioId,
                            ZonaNombre = zona.Nombre,
                            MetodoEnvioId = metodo.MetodoEnvioId,
                            MetodoNombre = metodo.Nombre,
                            Precio = tarifa.Precio,
                            TiempoEstimadoDias = tarifa.TiempoEstimadoDias ?? metodo.TiempoEstimadoDias,
                            DesdeMontoBase = false
                        });
                    }
                }

                return ResultadoOperacion<TarifaEnvioPublicaDto>.SetExito(new TarifaEnvioPublicaDto
                {
                    ZonaEnvioId = zona?.ZonaEnvioId,
                    ZonaNombre = zona?.Nombre,
                    MetodoEnvioId = metodo.MetodoEnvioId,
                    MetodoNombre = metodo.Nombre,
                    Precio = metodo.MontoBase,
                    TiempoEstimadoDias = metodo.TiempoEstimadoDias,
                    DesdeMontoBase = true
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo tarifa de envío.");
                return ResultadoOperacion<TarifaEnvioPublicaDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<List<ZonaEnvioDto>>> ListarAdminAsync()
        {
            try
            {
                var zonas = await _context.ZonasEnvio.AsNoTracking()
                    .Include(z => z.Coberturas)
                    .Include(z => z.Tarifas)
                    .OrderBy(z => z.Orden).ThenBy(z => z.Nombre)
                    .ToListAsync();
                return ResultadoOperacion<List<ZonaEnvioDto>>.SetExito(zonas.Select(Mapear).ToList());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error listando zonas de envío.");
                return ResultadoOperacion<List<ZonaEnvioDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<ZonaEnvioDto>> GuardarAsync(GuardarZonaEnvioDto dto, int? id)
        {
            // Todo o nada: la zona, sus coberturas y sus tarifas se guardan juntas.
            await using var trx = await _context.Database.BeginTransactionAsync();
            try
            {
                if (dto == null || string.IsNullOrWhiteSpace(dto.Nombre))
                    return ResultadoOperacion<ZonaEnvioDto>.SetError("El nombre es obligatorio.");

                // Coberturas: se valida que existan y que la jerarquía sea coherente.
                var coberturasValidas = new List<(string Dep, string? Prov, string? Dist)>();
                foreach (var cob in dto.Coberturas ?? new())
                {
                    var dep = NormalizarCodigo(cob.DepartamentoCodigo, 2);
                    if (dep == null) continue;
                    var prov = NormalizarCodigo(cob.ProvinciaCodigo, 4);
                    var dist = NormalizarCodigo(cob.DistritoCodigo, 6);
                    if (dist != null)
                    {
                        var d = await _context.Distritos.AsNoTracking()
                            .Where(x => x.DistritoId == dist)
                            .Select(x => new { x.ProvinciaId, x.Provincia.DepartamentoId })
                            .FirstOrDefaultAsync();
                        if (d == null || d.DepartamentoId != dep || (prov != null && d.ProvinciaId != prov))
                            return ResultadoOperacion<ZonaEnvioDto>.SetError("Hay un distrito que no corresponde a su provincia o departamento.");
                        prov = d.ProvinciaId;
                    }
                    else if (prov != null)
                    {
                        var okProv = await _context.Provincias.AsNoTracking().AnyAsync(x => x.ProvinciaId == prov && x.DepartamentoId == dep);
                        if (!okProv)
                            return ResultadoOperacion<ZonaEnvioDto>.SetError("Hay una provincia que no corresponde a su departamento.");
                    }
                    else if (!await _context.Departamentos.AsNoTracking().AnyAsync(x => x.DepartamentoId == dep))
                    {
                        return ResultadoOperacion<ZonaEnvioDto>.SetError("Hay un departamento que no existe.");
                    }
                    if (!coberturasValidas.Contains((dep, prov, dist)))
                        coberturasValidas.Add((dep, prov, dist));
                }

                ZonaEnvio zona;
                if (id == null)
                {
                    zona = new ZonaEnvio();
                    _context.ZonasEnvio.Add(zona);
                }
                else
                {
                    var existente = await _context.ZonasEnvio
                        .Include(z => z.Coberturas)
                        .Include(z => z.Tarifas)
                        .FirstOrDefaultAsync(z => z.ZonaEnvioId == id);
                    if (existente == null)
                        return ResultadoOperacion<ZonaEnvioDto>.SetError("Zona de envío no encontrada.");
                    zona = existente;
                }

                zona.Nombre = dto.Nombre.Trim();
                zona.Descripcion = string.IsNullOrWhiteSpace(dto.Descripcion) ? null : dto.Descripcion.Trim();
                zona.Orden = dto.Orden;
                zona.Activa = dto.Activa;
                await _context.SaveChangesAsync();

                _context.ZonasEnvioCobertura.RemoveRange(
                    await _context.ZonasEnvioCobertura.Where(c => c.ZonaEnvioId == zona.ZonaEnvioId).ToListAsync());
                foreach (var (dep, prov, dist) in coberturasValidas)
                {
                    _context.ZonasEnvioCobertura.Add(new ZonaEnvioCobertura
                    {
                        ZonaEnvioId = zona.ZonaEnvioId,
                        DepartamentoCodigo = dep,
                        ProvinciaCodigo = prov,
                        DistritoCodigo = dist
                    });
                }

                var tarifas = dto.Tarifas ?? new List<GuardarTarifaEnvioDto>();
                var metodoIds = tarifas.Select(t => t.MetodoEnvioId).Distinct().ToList();
                var metodosValidos = metodoIds.Count == 0
                    ? new HashSet<int>()
                    : (await _context.MetodosEnvio.Where(m => metodoIds.Contains(m.MetodoEnvioId))
                        .Select(m => m.MetodoEnvioId).ToListAsync()).ToHashSet();

                _context.TarifasEnvio.RemoveRange(
                    await _context.TarifasEnvio.Where(t => t.ZonaEnvioId == zona.ZonaEnvioId).ToListAsync());
                var vistos = new HashSet<int>();
                foreach (var tarifa in tarifas)
                {
                    if (!metodosValidos.Contains(tarifa.MetodoEnvioId) || !vistos.Add(tarifa.MetodoEnvioId))
                        continue;
                    _context.TarifasEnvio.Add(new TarifaEnvio
                    {
                        ZonaEnvioId = zona.ZonaEnvioId,
                        MetodoEnvioId = tarifa.MetodoEnvioId,
                        Precio = Math.Round(Math.Max(0, tarifa.Precio), 2),
                        TiempoEstimadoDias = tarifa.TiempoEstimadoDias is > 0 ? tarifa.TiempoEstimadoDias : null,
                        Activa = tarifa.Activa
                    });
                }

                await _context.SaveChangesAsync();
                await trx.CommitAsync();
                var recargada = await _context.ZonasEnvio.AsNoTracking()
                    .Include(z => z.Coberturas)
                    .Include(z => z.Tarifas)
                    .FirstAsync(z => z.ZonaEnvioId == zona.ZonaEnvioId);
                return ResultadoOperacion<ZonaEnvioDto>.SetExito(Mapear(recargada));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error guardando zona de envío.");
                return ResultadoOperacion<ZonaEnvioDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<bool>> EliminarAsync(int id)
        {
            try
            {
                var zona = await _context.ZonasEnvio.FirstOrDefaultAsync(z => z.ZonaEnvioId == id);
                if (zona == null)
                    return ResultadoOperacion<bool>.SetError("Zona de envío no encontrada.");
                _context.ZonasEnvio.Remove(zona);
                await _context.SaveChangesAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando zona de envío {Id}.", id);
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        private async Task<ZonaEnvio?> ResolverZonaAsync(string departamento, string? provincia, string? distrito)
        {
            var coberturas = await _context.ZonasEnvioCobertura.AsNoTracking()
                .Include(c => c.ZonaEnvio)
                .Where(c => c.ZonaEnvio.Activa && c.DepartamentoCodigo == departamento)
                .ToListAsync();

            (int Especificidad, ZonaEnvio Zona)? mejor = null;
            foreach (var c in coberturas)
            {
                int espec;
                if (c.ProvinciaCodigo == null)
                    espec = 1;
                else if (c.ProvinciaCodigo != provincia)
                    continue;
                else if (c.DistritoCodigo == null)
                    espec = 2;
                else if (c.DistritoCodigo != distrito)
                    continue;
                else
                    espec = 3;

                if (mejor == null
                    || espec > mejor.Value.Especificidad
                    || (espec == mejor.Value.Especificidad && c.ZonaEnvio.Orden < mejor.Value.Zona.Orden))
                {
                    mejor = (espec, c.ZonaEnvio);
                }
            }

            return mejor?.Zona;
        }

        private static string? NormalizarCodigo(string? valor, int largo)
        {
            if (string.IsNullOrWhiteSpace(valor)) return null;
            var t = valor.Trim();
            return t.Length == largo ? t : null;
        }

        private static ZonaEnvioDto Mapear(ZonaEnvio z) => new()
        {
            ZonaEnvioId = z.ZonaEnvioId,
            Nombre = z.Nombre,
            Descripcion = z.Descripcion,
            Orden = z.Orden,
            Activa = z.Activa,
            Coberturas = z.Coberturas
                .OrderBy(c => c.DepartamentoCodigo).ThenBy(c => c.ProvinciaCodigo).ThenBy(c => c.DistritoCodigo)
                .Select(c => new ZonaEnvioCoberturaDto
                {
                    ZonaEnvioCoberturaId = c.ZonaEnvioCoberturaId,
                    DepartamentoCodigo = c.DepartamentoCodigo,
                    ProvinciaCodigo = c.ProvinciaCodigo,
                    DistritoCodigo = c.DistritoCodigo
                })
                .ToList(),
            Tarifas = z.Tarifas
                .OrderBy(t => t.MetodoEnvioId)
                .Select(t => new TarifaEnvioDto
                {
                    TarifaEnvioId = t.TarifaEnvioId,
                    MetodoEnvioId = t.MetodoEnvioId,
                    Precio = t.Precio,
                    TiempoEstimadoDias = t.TiempoEstimadoDias,
                    Activa = t.Activa
                })
                .ToList()
        };
    }
}
