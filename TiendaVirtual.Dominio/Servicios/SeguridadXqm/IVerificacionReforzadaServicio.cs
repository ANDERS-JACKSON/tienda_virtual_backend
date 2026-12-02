namespace TiendaVirtual.Dominio.Servicios.SeguridadXqm
{
    /// <summary>
    /// "Step-up": antes de una acción de privilegio (otorgar ADMIN/VERIFICADOR,
    /// reactivar o resetear la clave de un administrador) se exige el código TOTP
    /// vigente del administrador que la ejecuta. Un JWT robado no basta.
    /// </summary>
    public interface IVerificacionReforzadaServicio
    {
        /// <summary>Devuelve null si el código es válido; si no, el mensaje de error.</summary>
        Task<string?> VerificarAsync(Guid adminId, string? codigo);
    }
}
