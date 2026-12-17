using System.ComponentModel.DataAnnotations;
using BibliotecaMvc.Disponibilidad;
using BibliotecaMvc.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace BibliotecaMvc.Controllers;

[ApiController]
[Route("api/auth")]
[SinRestriccionHoraria]
public class AuthApiController : ControllerBase
{
    
    private const string EsquemaCookie = "Identity.Application";

    private readonly UserManager<IdentityUser> _users;
    private readonly SignInManager<IdentityUser> _signIn;
    private readonly IJwtTokenService _jwt;

    public AuthApiController(UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn, IJwtTokenService jwt)
        => (_users, _signIn, _jwt) = (users, signIn, jwt);

    public record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

    public record LoginResponse(string AccessToken, string TokenType, DateTime ExpiresAtUtc, string Email, string[] Roles);

    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Login([FromBody] LoginRequest req)
    {
        var user = await _users.FindByEmailAsync(req.Email);
        if (user is null) return Invalido();

        var result = await _signIn.CheckPasswordSignInAsync(user, req.Password, lockoutOnFailure: true);
        if (result.IsLockedOut)
            return Problem(title: "Cuenta bloqueada temporalmente.", statusCode: StatusCodes.Status429TooManyRequests);
        if (!result.Succeeded) return Invalido();

        var roles = (await _users.GetRolesAsync(user)).ToArray();
        var (token, expires) = _jwt.Create(user, roles);
        return Ok(new LoginResponse(token, "Bearer", expires, user.Email!, roles));
    }

    
    [HttpGet("token")]
    [Authorize(AuthenticationSchemes = EsquemaCookie)]
    [ResponseCache(NoStore = true)]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Token()
    {
        var user = await _users.GetUserAsync(User);
        if (user is null) return Unauthorized();

        var roles = (await _users.GetRolesAsync(user)).ToArray();
        var (token, expires) = _jwt.Create(user, roles);
        return Ok(new LoginResponse(token, "Bearer", expires, user.Email!, roles));
    }

    private IActionResult Invalido() =>
        Problem(title: "Credenciales inválidas.", statusCode: StatusCodes.Status401Unauthorized);
}