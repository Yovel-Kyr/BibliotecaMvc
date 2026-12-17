using BibliotecaMvc.Security;
using BibliotecaMvc.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using BibliotecaMvc.Disponibilidad;
namespace BibliotecaMvc.Controllers;

[AllowAnonymous]
[SinRestriccionHoraria]
public class AccountController : Controller
{
    private readonly UserManager<IdentityUser> _users;
    private readonly SignInManager<IdentityUser> _signIn;
    private readonly IJwtTokenService _jwt;

    public AccountController(UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn, IJwtTokenService jwt)
        => (_users, _signIn, _jwt) = (users, signIn, jwt);

    // Emite el JWT con los roles reales del usuario en una cookie HttpOnly
    private async Task EmitirTokenAsync(IdentityUser user)
    {
        var roles = await _users.GetRolesAsync(user);
        var (token, expires) = _jwt.Create(user, roles);
        Response.Cookies.Append(JwtSettings.CookieName, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Expires = expires,
            IsEssential = true,
            Path = "/"
        });
    }

    [HttpGet]
    public IActionResult Register() => View(new RegisterViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var user = new IdentityUser { UserName = vm.Email, Email = vm.Email };
        var result = await _users.CreateAsync(user, vm.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(vm);
        }

        await _users.AddToRoleAsync(user, "User");
        await _signIn.SignInAsync(user, isPersistent: false);
        await EmitirTokenAsync(user);
        TempData["Success"] = "Cuenta creada. ¡Bienvenido!";
        return RedirectToAction("Index", "Libros");
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel vm, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid) return View(vm);

        var result = await _signIn.PasswordSignInAsync(vm.Email, vm.Password, vm.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            var usuario = await _users.FindByEmailAsync(vm.Email) ?? await _users.FindByNameAsync(vm.Email);
            if (usuario is not null) await EmitirTokenAsync(usuario);

            TempData["Success"] = "Sesión iniciada.";
            return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
                ? LocalRedirect(returnUrl)
                : RedirectToAction("Index", "Libros");
        }

        ModelState.AddModelError(string.Empty, result.IsLockedOut
            ? "Cuenta bloqueada temporalmente por demasiados intentos."
            : "Credenciales inválidas.");
        return View(vm);
    }

    [Authorize]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signIn.SignOutAsync();
        Response.Cookies.Delete(JwtSettings.CookieName);
        TempData["Success"] = "Sesión cerrada.";
        return RedirectToAction("Index", "Libros");
    }

    [HttpGet]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }
}