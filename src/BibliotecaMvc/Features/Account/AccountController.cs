using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BibliotecaMvc.Features.Account;

[AllowAnonymous]
[Route("cuenta/[action]", Order = 0)]
[Route("Account/[action]", Order = 1)]
[SinRestriccionHoraria]
public class AccountController : Controller
{
    private readonly AuthService _auth;
    private readonly IJwtCookieService _cookie;

    public AccountController(AuthService auth, IJwtCookieService cookie) => (_auth, _cookie) = (auth, cookie);

    [HttpGet]
    public IActionResult Register() => View(new RegisterViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel vm)
    {
        // La longitud mínima se comprueba sin los espacios de los extremos.
        var nombre = vm.NombreCompleto?.Trim() ?? "";
        if (ModelState.IsValid && nombre.Length < 2)
            ModelState.AddModelError(nameof(vm.NombreCompleto), "El nombre debe tener al menos 2 caracteres.");

        if (!ModelState.IsValid) return View(vm);

        var (result, user) = await _auth.RegistrarAsync(vm.Email, vm.Password, nombre);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(vm);
        }

        await _cookie.EmitirAsync(HttpContext, user, recordar: false);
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

        var login = await _auth.ValidarCredencialesAsync(vm.Email, vm.Password);
        if (login.Estado == EstadoLogin.Ok)
        {
            // El token viaja solo en la cookie HttpOnly: nunca en el HTML ni en JSON.
            await _cookie.EmitirAsync(HttpContext, login.User!, vm.RememberMe);

            TempData["Success"] = "Sesión iniciada.";
            return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
                ? LocalRedirect(returnUrl)
                : RedirectToAction("Index", "Libros");
        }

        ModelState.AddModelError(string.Empty, login.Estado == EstadoLogin.Bloqueado
            ? "Cuenta bloqueada temporalmente por demasiados intentos."
            : "Credenciales inválidas.");
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _cookie.CerrarAsync(HttpContext);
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