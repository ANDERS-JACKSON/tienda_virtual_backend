using TiendaVirtual.Api.Servicios;
using TiendaVirtual.Dominio.Servicios.SeguridadXqm;
using TiendaVirtual.Dominio.Servicios.SeguridadXqm.Implementacion;
using TiendaVirtual.Dominio.Servicios.Sistema;
using TiendaVirtual.Dominio.Servicios.Sistema.Implementacion;

namespace TiendaVirtual.Api.Extensiones
{
    public static class RegistroServiciosSeguridad
    {
        public static IServiceCollection AgregarServiciosSeguridad(this IServiceCollection services)
        {
            services.AddScoped<JwtTokenService>();
            services.AddScoped<ITwoFactorService, TwoFactorService>();
            services.AddScoped<IGoogleAuthServicio, GoogleAuthServicio>();
            services.AddScoped<ITurnstileService, TurnstileService>();
            services.AddScoped<ICloudinaryFirmaService, CloudinaryFirmaService>();
            services.AddSingleton<IAlmacenMedia, AlmacenMedia>();
            services.AddSingleton<IAuditoriaServicio, AuditoriaServicio>();
            services.AddScoped<IAutenticacionServicio, AutenticacionServicio>();
            services.AddScoped<IVerificacionReforzadaServicio, VerificacionReforzadaServicio>();
            services.AddScoped<IUsuarioAdminServicio, UsuarioAdminServicio>();
            services.AddScoped<IUsuarioPerfilServicio, UsuarioPerfilServicio>();
            services.AddScoped<IEnumeracionServicio, EnumeracionServicio>();
            services.AddScoped<IUbigeoServicio, UbigeoServicio>();
            services.AddScoped<IUbigeoAdminServicio, UbigeoAdminServicio>();
            return services;
        }
    }
}
