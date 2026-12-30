using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BibliotecaMvc.Features.Account;

[ApiController]
[Route("api/auth")]
[SinRestriccionHoraria]
public class AuthApiController : ControllerBase
{
    private readonly AuthService _auth;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IJwtTokenService _jwt;
    private readonly ITokenRevocationService _revocacion;
    private readonly ILogger<AuthApiController> _log;

    public AuthApiController(AuthService auth, UserManager<ApplicationUser> users, IJwtTokenService jwt,
        ITokenRevocationService revocacion, ILogger<AuthApiController> log)
        => (_auth, _users, _jwt, _revocacion, _log) = (auth, users, jwt, revocacion, log);

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(SecurityConstants.PoliticaLogin)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Login([FromBody] LoginRequest req)
    {
        var login = await _auth.ValidarCredencialesAsync(req.Email, req.Password);
        Auditar(login.Motivo, req.Email);

        if (login.Estado == EstadoLogin.Bloqueado)
            return Problem(title: "Cuenta bloqueada temporalmente.", statusCode: StatusCodes.Status429TooManyRequests);
        if (login.Estado != EstadoLogin.Ok)
            return Problem(title: "Credenciales inválidas.", statusCode: StatusCodes.Status401Unauthorized);

        var user = login.User!;
        var roles = (await _users.GetRolesAsync(user)).ToArray();
        var (token, expires) = _jwt.Create(user, roles);
        return Ok(new LoginResponse(token, "Bearer", expires, user.Email!, roles));
    }

    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await _revocacion.RevocarAsync(User, ct);
        Auditar("token revocado", User.Identity?.Name ?? "");
        return NoContent();
    }

    private void Auditar(string evento, string email) =>
        _log.LogInformation("Auditoría de autenticación API: {Evento}. Usuario {Email}, IP {Ip}.",
            evento, email, HttpContext.Connection.RemoteIpAddress);
}
