using BibliotecaMvc.Domain;
using BibliotecaMvc.Domain.Validation;
using BibliotecaMvc.Infrastructure.Security;
using Xunit;

namespace BibliotecaMvc.Tests;

public class SeguridadTests
{
    [Fact]
    public void Token_IncluyeLosClaimsRequeridos()
    {
        var settings = new JwtSettings { Key = new string('k', 64), Issuer = "i", Audience = "a" };
        var servicio = new JwtTokenService(settings, TimeProvider.System);
        var user = new ApplicationUser { Id = "u1", Email = "a@b.c", NombreCompleto = "Ana" };

        var (token, _) = servicio.Create(user, new[] { "User" });
        var jwt = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(token);

        foreach (var tipo in new[] { "sub", "email", "role", "NombreCompleto", "jti" })
            Assert.Contains(jwt.Claims, c => c.Type == tipo);
    }

    [Fact]
    public void AnioPublicacion_NoAdmiteElFuturo()
    {
        var regla = new AnioNoFuturoAttribute();

        Assert.True(regla.IsValid(DateTime.Today.Year));
        Assert.False(regla.IsValid(DateTime.Today.Year + 1));
    }
}
