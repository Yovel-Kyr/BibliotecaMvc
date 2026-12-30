using System.Globalization;
using System.Security.Claims;

namespace BibliotecaMvc.Infrastructure.Security;

public static class RevocacionExtensions
{
    public static DateTimeOffset? Expiracion(this ClaimsPrincipal principal) =>
        long.TryParse(principal.FindFirst("exp")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var s)
            ? DateTimeOffset.FromUnixTimeSeconds(s)
            : null;

    /// <summary>Revoca el token (por jti) hasta su expiración natural.</summary>
    public static Task RevocarAsync(this ITokenRevocationService servicio, ClaimsPrincipal principal,
        CancellationToken ct = default)
    {
        var jti = principal.FindFirst("jti")?.Value;
        return jti is not null && principal.Expiracion() is { } exp
            ? servicio.RevokeAsync(jti, exp, ct)
            : Task.CompletedTask;
    }
}
