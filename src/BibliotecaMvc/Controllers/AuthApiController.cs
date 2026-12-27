using System.ComponentModel.DataAnnotations;
using BibliotecaMvc.Disponibilidad;
using BibliotecaMvc.Models;
using BibliotecaMvc.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BibliotecaMvc.Controllers;

[ApiController]
[Route("api/auth")]
[SinRestriccionHoraria]
public class AuthApiController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly IJwtTokenService _jwt;
    private readonly ISesionWeb _sesion;
    private readonly ILogger<AuthApiController> _log;

    public AuthApiController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn,
        IJwtTokenService jwt, ISesionWeb sesion, ILogger<AuthApiController> log)
        => (_users, _signIn, _jwt, _sesion, _log) = (users, signIn, jwt, sesion, log);

    public record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

    public record LoginResponse(string AccessToken, string TokenType, DateTime ExpiresAtUtc, string Email, string[] Roles);

    /// <summary>Para Swagger y clientes de API. El sitio web no usa este endpoint.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(SesionConstantes.PoliticaLogin)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Login([FromBody] LoginRequest req)
    {
        var user = await _users.FindByEmailAsync(req.Email);
        if (user is null) return Invalido(req.Email, "usuario inexistente");

        var result = await _signIn.CheckPasswordSignInAsync(user, req.Password, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            Auditar("cuenta bloqueada", req.Email);
            return Problem(title: "Cuenta bloqueada temporalmente.", statusCode: StatusCodes.Status429TooManyRequests);
        }
        if (!result.Succeeded) return Invalido(req.Email, "contraseña incorrecta");

        var roles = (await _users.GetRolesAsync(user)).ToArray();
        var (token, expires) = _jwt.Create(user, roles, Guid.NewGuid().ToString("N"));
        Auditar("token emitido", req.Email);
        return Ok(new LoginResponse(token, "Bearer", expires, user.Email!, roles));
    }

    /// <summary>Revoca el token con el que se llama.</summary>
    [HttpPost("logout")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await _sesion.RevocarTokenAsync(User, ct);
        Auditar("token revocado", User.Identity?.Name ?? "");
        return NoContent();
    }

    private void Auditar(string evento, string email) =>
        _log.LogInformation("Auditoría de autenticación API: {Evento}. Usuario {Email}, IP {Ip}.",
            evento, email, HttpContext.Connection.RemoteIpAddress);

    private IActionResult Invalido(string email, string motivo)
    {
        Auditar(motivo, email);
        return Problem(title: "Credenciales inválidas.", statusCode: StatusCodes.Status401Unauthorized);
    }
}