using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BibliotecaMvc.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;

namespace BibliotecaMvc.Security;

public interface ISesionWeb
{
    Task IniciarAsync(HttpContext http, ApplicationUser user, bool persistente);
    Task CerrarAsync(HttpContext http);
    Task RevocarTokenAsync(ClaimsPrincipal principal, CancellationToken ct = default);
}

public sealed class SesionWeb : ISesionWeb
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly IJwtTokenService _jwt;
    private readonly ITokenRevocationService _revocacion;
    private readonly TimeProvider _time;

    public SesionWeb(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn,
        IJwtTokenService jwt, ITokenRevocationService revocacion, TimeProvider time)
        => (_users, _signIn, _jwt, _revocacion, _time) = (users, signIn, jwt, revocacion, time);

    public async Task IniciarAsync(HttpContext http, ApplicationUser user, bool persistente)
    {
        var sid = Guid.NewGuid().ToString("N");
        var propiedades = new AuthenticationProperties { IsPersistent = persistente };
        propiedades.Items[SesionConstantes.Sid] = sid;

        var claimsExtra = new List<Claim>();
        if (!string.IsNullOrWhiteSpace(user.NombreCompleto))
            claimsExtra.Add(new Claim("NombreCompleto", user.NombreCompleto.Trim()));

        await _signIn.SignInWithClaimsAsync(user, propiedades, claimsExtra);

        var roles = await _users.GetRolesAsync(user);
        var (token, expires) = _jwt.Create(user, roles, sid);
        http.Response.Cookies.Append(JwtSettings.CookieName, token, JwtSettings.OpcionesCookie(http, expires));
    }

    public async Task CerrarAsync(HttpContext http)
    {
        var cookie = await http.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        if (cookie.Properties is not null
            && cookie.Properties.Items.TryGetValue(SesionConstantes.Sid, out var sid)
            && !string.IsNullOrEmpty(sid))
        {
            await _revocacion.RevokeAsync(sid, _time.GetUtcNow() + SesionConstantes.DuracionCookie, http.RequestAborted);
        }

        var bearer = await http.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
        if (bearer.Succeeded) await RevocarTokenAsync(bearer.Principal, http.RequestAborted);

        await _signIn.SignOutAsync();
        http.Response.Cookies.Delete(JwtSettings.CookieName, JwtSettings.OpcionesCookie(http));
    }

    public async Task RevocarTokenAsync(ClaimsPrincipal principal, CancellationToken ct = default)
    {
        var jti = principal.FindFirstValue(JwtRegisteredClaimNames.Jti);
        var exp = principal.FindFirstValue(JwtRegisteredClaimNames.Exp);
        if (jti is not null && long.TryParse(exp, NumberStyles.Integer, CultureInfo.InvariantCulture, out var segundos))
            await _revocacion.RevokeAsync(jti, DateTimeOffset.FromUnixTimeSeconds(segundos), ct);

        var sid = principal.FindFirstValue(SesionConstantes.Sid);
        if (sid is not null)
            await _revocacion.RevokeAsync(sid, _time.GetUtcNow() + SesionConstantes.DuracionCookie, ct);
    }
}