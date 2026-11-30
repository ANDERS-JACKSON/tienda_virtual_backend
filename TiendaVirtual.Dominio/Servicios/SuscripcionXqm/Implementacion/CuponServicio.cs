using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TiendaVirtual.Comun.Enumeracion;
using TiendaVirtual.Dominio.Extensiones.VendedorXqm;
using TiendaVirtual.Dominio.Modelo.VendedorXqm;
using TiendaVirtual.Dominio.Utilidad;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.VendedorXqm;

namespace TiendaVirtual.Dominio.Servicios.SuscripcionXqm.Implementacion
{
    public class CuponServicio : ICuponServicio
    {
        private readonly TiendaVirtualDbContext _context;
        private readonly ILogger<CuponServicio> _logger;

        public CuponServicio(TiendaVirtualDbContext context, ILogger<CuponServicio> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<ResultadoOperacion<List<CuponDto>>> ListarAsync()
        {
            try
            {
                var cupones = await _context.Cupones.AsNoTracking()
                    .OrderByDescending(c => c.CuponId)
                    .ToListAsync();
                return ResultadoOperacion<List<CuponDto>>.SetExito(cupones.Select(c => c.ToDto()).ToList());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en CuponServicio.ListarAsync");
                return ResultadoOperacion<List<CuponDto>>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<CuponDto>> CrearAsync(CrearCuponDto dto)
        {
            try
            {
                var codigo = dto.Codigo.Trim().ToUpperInvariant();
                if (await _context.Cupones.AnyAsync(c => c.Codigo == codigo))
                    return ResultadoOperacion<CuponDto>.SetError("Ya existe un cupón con ese código.");

                var tipo = (TipoDescuentoCupon)dto.TipoDescuento.Id;
                var errorTipo = ValidarCoherenciaTipo(tipo, dto.ValorDescuento, dto.MesesGratis);
                if (errorTipo != null)
                    return ResultadoOperacion<CuponDto>.SetError(errorTipo);

                var errorTope = ValidarTopeYLimite(tipo, dto.DescuentoMaximo, dto.LimitePorUsuario);
                if (errorTope != null)
                    return ResultadoOperacion<CuponDto>.SetError(errorTope);

                var fechaInicio = NormalizarFecha(dto.FechaInicio);
                var validoHasta = NormalizarFecha(dto.ValidoHasta);
                var errorFechas = ValidarFechas(fechaInicio, validoHasta);
                if (errorFechas != null)
                    return ResultadoOperacion<CuponDto>.SetError(errorFechas);

                var cupon = new Cupon
                {
                    Codigo = codigo,
                    TipoDescuento = tipo,
                    ValorDescuento = dto.ValorDescuento,
                    DescuentoMaximo = NormalizarDescuentoMaximo(tipo, dto.DescuentoMaximo),
                    MesesGratis = (short)dto.MesesGratis,
                    UsosMaximos = NormalizarUsosMaximos(dto.UsosMaximos),
                    LimitePorUsuario = NormalizarLimite(dto.LimitePorUsuario),
                    UsosRealizados = 0,
                    FechaInicio = fechaInicio,
                    ValidoHasta = validoHasta,
                    Activo = true,
                    Descripcion = string.IsNullOrWhiteSpace(dto.Descripcion) ? null : dto.Descripcion.Trim()
                };
                _context.Cupones.Add(cupon);
                await _context.SaveChangesAsync();
                return ResultadoOperacion<CuponDto>.SetExito(cupon.ToDto());
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Error en CuponServicio.CrearAsync");
                return ResultadoOperacion<CuponDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en CuponServicio.CrearAsync");
                return ResultadoOperacion<CuponDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<CuponDto>> ActualizarAsync(int id, ActualizarCuponDto dto)
        {
            try
            {
                if (dto == null)
                    return ResultadoOperacion<CuponDto>.SetError("Datos requeridos.");

                var cupon = await _context.Cupones.FirstOrDefaultAsync(x => x.CuponId == id);
                if (cupon == null)
                    return ResultadoOperacion<CuponDto>.SetError("Cupón no encontrado.");

                var errorTipo = ValidarCoherenciaTipo(cupon.TipoDescuento, dto.ValorDescuento, dto.MesesGratis);
                if (errorTipo != null)
                    return ResultadoOperacion<CuponDto>.SetError(errorTipo);

                var errorTope = ValidarTopeYLimite(cupon.TipoDescuento, dto.DescuentoMaximo, dto.LimitePorUsuario);
                if (errorTope != null)
                    return ResultadoOperacion<CuponDto>.SetError(errorTope);

                var fechaInicio = NormalizarFecha(dto.FechaInicio);
                var validoHasta = NormalizarFecha(dto.ValidoHasta);
                var errorFechas = ValidarFechas(fechaInicio, validoHasta);
                if (errorFechas != null)
                    return ResultadoOperacion<CuponDto>.SetError(errorFechas);

                var usosMaximos = NormalizarUsosMaximos(dto.UsosMaximos);
                if (usosMaximos.HasValue && usosMaximos.Value < cupon.UsosRealizados)
                    return ResultadoOperacion<CuponDto>.SetError(
                        $"Los usos máximos no pueden ser menores a los usos ya realizados ({cupon.UsosRealizados}).");

                cupon.ValorDescuento = dto.ValorDescuento;
                cupon.DescuentoMaximo = NormalizarDescuentoMaximo(cupon.TipoDescuento, dto.DescuentoMaximo);
                cupon.MesesGratis = (short)dto.MesesGratis;
                cupon.UsosMaximos = usosMaximos;
                cupon.LimitePorUsuario = NormalizarLimite(dto.LimitePorUsuario);
                cupon.FechaInicio = fechaInicio;
                cupon.ValidoHasta = validoHasta;
                cupon.Activo = dto.Activo;
                cupon.Descripcion = string.IsNullOrWhiteSpace(dto.Descripcion) ? null : dto.Descripcion.Trim();

                await _context.SaveChangesAsync();
                return ResultadoOperacion<CuponDto>.SetExito(cupon.ToDto());
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Error en CuponServicio.ActualizarAsync");
                return ResultadoOperacion<CuponDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en CuponServicio.ActualizarAsync");
                return ResultadoOperacion<CuponDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }

        }

        public async Task<ResultadoOperacion<bool>> DesactivarAsync(int id)
        {
            try
            {
                var cupon = await _context.Cupones.FirstOrDefaultAsync(x => x.CuponId == id);
                if (cupon == null)
                    return ResultadoOperacion<bool>.SetError("Cupón no encontrado.");
                cupon.Activo = false;
                await _context.SaveChangesAsync();
                return ResultadoOperacion<bool>.SetExito(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en CuponServicio.DesactivarAsync");
                return ResultadoOperacion<bool>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        public async Task<ResultadoOperacion<CuponValidadoDto>> ValidarAsync(Guid usuarioId, ValidarCuponDto dto)
        {
            try
            {
                var codigo = dto.Codigo.Trim().ToUpperInvariant();
                var cupon = await _context.Cupones.AsNoTracking().FirstOrDefaultAsync(c => c.Codigo == codigo);

                if (cupon == null)
                    return ExitoValidacion(false, "Cupón no encontrado.");

                if (!cupon.Activo)
                    return ExitoValidacion(false, "Cupón inactivo.");

                var ahora = DateTime.UtcNow;
                if (cupon.FechaInicio.HasValue && cupon.FechaInicio.Value > ahora)
                    return ExitoValidacion(false, "Este cupón aún no está vigente.");

                if (cupon.ValidoHasta.HasValue && cupon.ValidoHasta.Value < ahora)
                    return ExitoValidacion(false, "Cupón vencido.");

                if (cupon.UsosMaximos.HasValue && cupon.UsosRealizados >= cupon.UsosMaximos)
                    return ExitoValidacion(false, "Cupón agotado.");

                var vendedor = await _context.Vendedores.AsNoTracking()
                    .FirstOrDefaultAsync(v => v.UsuarioId == usuarioId);
                if (vendedor == null)
                    return ExitoValidacion(false, "No tienes perfil de vendedor.");

                var usosDelVendedor = await _context.Suscripciones.CountAsync(s =>
                    s.VendedorId == vendedor.VendedorId && s.CuponId == cupon.CuponId);
                if (cupon.LimitePorUsuario is int limite && usosDelVendedor >= limite)
                    return ExitoValidacion(false, "Ya alcanzaste el límite de usos de este cupón.");

                var planEntrada = await SuscripcionBeneficiosHelper.ObtenerPlanEntradaAsync(_context);
                var esPlanEntrada = !dto.PlanId.HasValue || dto.PlanId == planEntrada?.PlanId;
                if (cupon.TipoDescuento == TipoDescuentoCupon.MesesGratis && !esPlanEntrada)
                    return ExitoValidacion(false,
                        $"Los cupones de meses gratis solo aplican al plan {planEntrada?.Nombre ?? "de entrada"}.");

                var elegibleMesesGratis = esPlanEntrada &&
                    await SuscripcionBeneficiosHelper.ElegibleMesesGratisAsync(_context, vendedor.VendedorId);
                var (mesesPruebaBase, mesesExtra, errorMeses) =
                    SuscripcionBeneficiosHelper.CalcularMesesGratis(elegibleMesesGratis, cupon);
                if (errorMeses != null)
                    return ExitoValidacion(false, errorMeses);

                var mesesGratisTotal = mesesPruebaBase + mesesExtra;

                decimal? precioOriginal = null;
                decimal? precioConDescuento = null;

                if (dto.PlanId.HasValue)
                {
                    var plan = await _context.Planes.AsNoTracking()
                        .FirstOrDefaultAsync(p => p.PlanId == dto.PlanId);
                    if (plan != null)
                    {
                        precioOriginal = plan.Precio;
                        precioConDescuento = CalcularPrecioConDescuento(plan.Precio, cupon);
                    }
                }

                return ResultadoOperacion<CuponValidadoDto>.SetExito(new CuponValidadoDto
                {
                    Valido = true,
                    Mensaje = "Cupón válido.",
                    Cupon = cupon.ToDto(),
                    PrecioOriginal = precioOriginal,
                    PrecioConDescuento = precioConDescuento,
                    MesesGratisTotal = mesesGratisTotal
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en CuponServicio.ValidarAsync");
                return ResultadoOperacion<CuponValidadoDto>.SetError("Ocurrió un error inesperado. Intente nuevamente.");
            }
        }

        private static ResultadoOperacion<CuponValidadoDto> ExitoValidacion(bool valido, string mensaje) =>
            ResultadoOperacion<CuponValidadoDto>.SetExito(new CuponValidadoDto
            {
                Valido = valido,
                Mensaje = mensaje
            });

        private static string? ValidarCoherenciaTipo(TipoDescuentoCupon tipo, decimal? valor, int mesesGratis) =>
            tipo switch
            {
                TipoDescuentoCupon.Porcentaje when valor is null or <= 0 or > 100 =>
                    "El porcentaje debe ser entre 1 y 100.",
                TipoDescuentoCupon.MontoFijo when valor is null or <= 0 =>
                    "El monto fijo debe ser mayor a 0.",
                TipoDescuentoCupon.MesesGratis when mesesGratis <= 0 =>
                    "Los meses gratis deben ser mayor a 0.",
                _ => null
            };

        private static string? ValidarTopeYLimite(
            TipoDescuentoCupon tipo, decimal? descuentoMaximo, int? limitePorUsuario)
        {
            if (descuentoMaximo is < 0)
                return "El tope del descuento no puede ser negativo.";
            if (tipo != TipoDescuentoCupon.Porcentaje && descuentoMaximo is > 0)
                return "El tope solo aplica cuando el descuento es un porcentaje.";
            if (limitePorUsuario is < 1)
                return "Los usos por vendedor deben ser al menos 1.";
            return null;
        }

        private static string? ValidarFechas(DateTime? fechaInicio, DateTime? validoHasta)
        {
            if (fechaInicio.HasValue && validoHasta.HasValue && fechaInicio.Value > validoHasta.Value)
                return "La fecha de inicio no puede ser posterior a la de vencimiento.";
            return null;
        }

        internal static decimal CalcularPrecioConDescuento(decimal precio, Cupon cupon)
        {
            decimal descuento = cupon.TipoDescuento switch
            {
                TipoDescuentoCupon.Porcentaje =>
                    Math.Round(precio * ((cupon.ValorDescuento ?? 0) / 100m), 2),
                TipoDescuentoCupon.MontoFijo =>
                    Math.Round(cupon.ValorDescuento ?? 0, 2),
                _ => 0
            };

            if (cupon.TipoDescuento == TipoDescuentoCupon.Porcentaje
                && cupon.DescuentoMaximo is > 0)
                descuento = Math.Min(descuento, cupon.DescuentoMaximo.Value);

            return Math.Max(0, Math.Round(precio - descuento, 2));
        }

        private static DateTime? NormalizarFecha(DateTime? fecha) =>
            fecha.HasValue ? FechaHoraUtil.AUtc(fecha.Value) : null;

        private static int? NormalizarUsosMaximos(int? usosMaximos) =>
            usosMaximos is null or <= 0 ? null : usosMaximos;

        private static int? NormalizarLimite(int? limite) =>
            limite is null or <= 0 ? null : limite;

        private static decimal? NormalizarDescuentoMaximo(TipoDescuentoCupon tipo, decimal? tope)
        {
            if (tipo != TipoDescuentoCupon.Porcentaje || tope is null or <= 0)
                return null;
            return Math.Round(tope.Value, 2);
        }
    }
}
