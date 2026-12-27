using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using BibliotecaMvc.Models;
using Microsoft.IdentityModel.Tokens;

namespace BibliotecaMvc.Security;

public interface IJwtTokenService
{
    (string Token, DateTime ExpiresAtUtc) Create(ApplicationUser user, IEnumerable<string> roles, string sessionId);
}

public sealed class JwtTokenService : IJwtTokenService
{
    private readonly JwtSettings _s;
    private readonly TimeProvider _time;

    public JwtTokenService(JwtSettings s, TimeProvider time) => (_s, _time) = (s, time);

    public (string Token, DateTime ExpiresAtUtc) Create(ApplicationUser user, IEnumerable<string> roles, string sessionId)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var expires = now.AddMinutes(_s.ExpirationMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email ?? ""),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new(SesionConstantes.Sid, sessionId),
            new("name", user.UserName ?? user.Email ?? "")
        };
        claims.AddRange(roles.Select(r => new Claim("role", r)));

        var creds = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_s.Key)), SecurityAlgorithms.HmacSha256);

        var jwt = new JwtSecurityToken(
            issuer: _s.Issuer,
            audience: _s.Audience,
            claims: claims,
            notBefore: now,
            expires: expires,
            signingCredentials: creds);

        return (new JwtSecurityTokenHandler().WriteToken(jwt), expires);
    }
}