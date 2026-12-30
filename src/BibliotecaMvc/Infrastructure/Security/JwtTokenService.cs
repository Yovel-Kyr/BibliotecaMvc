using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace BibliotecaMvc.Infrastructure.Security;

public interface IJwtTokenService
{
    (string Token, DateTime ExpiresAtUtc) Create(ApplicationUser user, IEnumerable<string> roles,
        DateTime? expiresAtUtc = null, bool persistente = false);
}

public sealed class JwtTokenService : IJwtTokenService
{
    private readonly JwtSettings _s;
    private readonly TimeProvider _time;

    public JwtTokenService(JwtSettings s, TimeProvider time) => (_s, _time) = (s, time);

    public (string Token, DateTime ExpiresAtUtc) Create(ApplicationUser user, IEnumerable<string> roles,
        DateTime? expiresAtUtc = null, bool persistente = false)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var expires = expiresAtUtc ?? now.AddMinutes(_s.ExpirationMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email ?? ""),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new("name", user.UserName ?? user.Email ?? ""),
            new(SecurityConstants.ClaimNombre, user.NombreCompleto?.Trim() ?? "")
        };
        claims.AddRange(roles.Select(r => new Claim("role", r)));
        if (persistente) claims.Add(new Claim(SecurityConstants.ClaimPersistente, "1"));

        var creds = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_s.Key)), SecurityAlgorithms.HmacSha256);

        var jwt = new JwtSecurityToken(_s.Issuer, _s.Audience, claims, now, expires, creds);

        return (new JwtSecurityTokenHandler().WriteToken(jwt), expires);
    }
}
