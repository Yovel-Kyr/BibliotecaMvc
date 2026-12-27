using BibliotecaMvc.Disponibilidad;
using BibliotecaMvc.Models;
using BibliotecaMvc.Security;
using BibliotecaMvc.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace BibliotecaMvc.Controllers;

[AllowAnonymous]
[SinRestriccionHoraria]
public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly ISesionWeb _sesion;

    public AccountController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn, ISesionWeb sesion)
        => (_users, _signIn, _sesion) = (users, signIn, sesion);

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

        var user = new ApplicationUser { UserName = vm.Email, Email = vm.Email, NombreCompleto = nombre };
        var result = await _users.CreateAsync(user, vm.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(vm);
        }

        await _users.AddToRoleAsync(user, "User");
        await _sesion.IniciarAsync(HttpContext, user, persistente: false);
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

        var user = await _users.FindByEmailAsync(vm.Email) ?? await _users.FindByNameAsync(vm.Email);
        var result = user is null
            ? Microsoft.AspNetCore.Identity.SignInResult.Failed
            : await _signIn.CheckPasswordSignInAsync(user, vm.Password, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            // El token viaja solo en la cookie HttpOnly: nunca en el HTML ni en JSON.
            await _sesion.IniciarAsync(HttpContext, user!, vm.RememberMe);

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
        await _sesion.CerrarAsync(HttpContext);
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