using Microsoft.AspNetCore.Identity;

namespace BibliotecaMvc.Infrastructure.Security;

/// <summary>Transporte web del JWT: una cookie HttpOnly que contiene únicamente el token.</summary>
public interface IJwtCookieService
{
    Task EmitirAsync(HttpContext http, ApplicationUser user, bool recordar);
    Task RenovarAsync(HttpContext http, ApplicationUser user);
    Task CerrarAsync(HttpContext http);
}

public sealed class JwtCookieService : IJwtCookieService
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly IJwtTokenService _jwt;
    private readonly ITokenRevocationService _revocacion;
    private readonly JwtSettings _settings;
    private readonly TimeProvider _time;

    public JwtCookieService(UserManager<ApplicationUser> users, IJwtTokenService jwt,
        ITokenRevocationService revocacion, JwtSettings settings, TimeProvider time)
        => (_users, _jwt, _revocacion, _settings, _time) = (users, jwt, revocacion, settings, time);

    public Task EmitirAsync(HttpContext http, ApplicationUser user, bool recordar)
    {
        var minutos = recordar ? _settings.RememberMinutes : _settings.ExpirationMinutes;
        return EscribirAsync(http, user, _time.GetUtcNow().UtcDateTime.AddMinutes(minutos), recordar);
    }

    // Tras editar el perfil: claims nuevos, misma expiración; el token anterior queda revocado.
    public async Task RenovarAsync(HttpContext http, ApplicationUser user)
    {
        if (http.User.Expiracion() is not { } expira) return;

        var persistente = http.User.HasClaim(c => c.Type == SecurityConstants.ClaimPersistente);
        await EscribirAsync(http, user, expira.UtcDateTime, persistente);
        await _revocacion.RevocarAsync(http.User, http.RequestAborted);
    }

    public async Task CerrarAsync(HttpContext http)
    {
        await _revocacion.RevocarAsync(http.User, http.RequestAborted);
        http.Response.Cookies.Delete(JwtSettings.CookieName, JwtSettings.OpcionesCookie(http));
    }

    private async Task EscribirAsync(HttpContext http, ApplicationUser user, DateTime expira, bool persistente)
    {
        var roles = await _users.GetRolesAsync(user);
        var (token, _) = _jwt.Create(user, roles, expira, persistente);
        // Sin "Recordarme" es una cookie de navegador (se borra al cerrarlo).
        http.Response.Cookies.Append(JwtSettings.CookieName, token,
            JwtSettings.OpcionesCookie(http, persistente ? expira : null));
    }
}
