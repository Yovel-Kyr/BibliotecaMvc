using BibliotecaMvc.Data;
using BibliotecaMvc.Disponibilidad;
using BibliotecaMvc.Models;
using BibliotecaMvc.Services;
using BibliotecaMvc.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaMvc.Controllers;

[Route("perfil")]
[Authorize(AuthenticationSchemes = "Identity.Application")]
[SinRestriccionHoraria]
public class PerfilController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly ApplicationDbContext _db;

    public PerfilController(UserManager<ApplicationUser> users, ApplicationDbContext db)
        => (_users, _db) = (users, db);

    public sealed class ActualizarCampoPerfilRequest
    {
        public string Campo { get; set; } = "";
        public string? Valor { get; set; }
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var perfil = await ObtenerAsync(ct);
        return perfil is null ? NotFound() : View(perfil);
    }

    [HttpGet("editar")]
    public async Task<IActionResult> Editar(CancellationToken ct)
    {
        var perfil = await ObtenerAsync(ct);
        if (perfil is null) return NotFound();

        return View(new EditarPerfilViewModel
        {
            NombreCompleto = perfil.NombreCompleto,
            Telefono = perfil.Telefono,
            AcercaDe = perfil.AcercaDe,
            Preset = perfil.TieneFoto ? null : AvatarPresets.Obtener(perfil.AvatarPreset).Clave,
            Actual = perfil
        });
    }

    [HttpPost("editar")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(2 * AvatarImagen.TamanoMaximoBytes)]
    public async Task<IActionResult> Editar(EditarPerfilViewModel vm, CancellationToken ct)
    {
        var user = await _users.GetUserAsync(User);
        if (user is null) return NotFound();

        var nombre = vm.NombreCompleto?.Trim() ?? "";
        if (ModelState.IsValid && nombre.Length < 2)
            ModelState.AddModelError(nameof(vm.NombreCompleto), "El nombre debe tener al menos 2 caracteres.");

        byte[]? bytes = null;
        string? mime = null;
        if (vm.Archivo is not null)
        {
            (bytes, mime, var error) = await AvatarImagen.LeerAsync(vm.Archivo, ct);
            if (error is not null) ModelState.AddModelError(nameof(vm.Archivo), error);
        }
        else if (vm.Preset is not null && !AvatarPresets.Existe(vm.Preset))
        {
            ModelState.AddModelError(nameof(vm.Preset), "El avatar elegido no existe.");
        }

        if (!ModelState.IsValid) return await VolverAEditarAsync(vm, ct);

        user.NombreCompleto = nombre;
        user.PhoneNumber = Limpiar(vm.Telefono);
        user.AcercaDe = Limpiar(vm.AcercaDe);

        if (bytes is not null)
        {
            user.AvatarBytes = bytes;
            user.AvatarMimeType = mime;
            user.AvatarPreset = null;
        }
        else if (vm.Preset is not null)
        {
            user.AvatarPreset = vm.Preset;
            user.AvatarBytes = null;
            user.AvatarMimeType = null;
        }

        var result = await _users.UpdateAsync(user);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return await VolverAEditarAsync(vm, ct);
        }

        TempData["Success"] = "Perfil actualizado.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("campo")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ActualizarCampo([FromBody] ActualizarCampoPerfilRequest req, CancellationToken ct)
    {
        var user = await _users.GetUserAsync(User);
        if (user is null) return NotFound();

        var valorLimpio = Limpiar(req.Valor);

        switch (req.Campo)
        {
            case nameof(EditarPerfilViewModel.NombreCompleto):
                if (string.IsNullOrWhiteSpace(valorLimpio) || valorLimpio.Length < 2)
                    return BadRequest(new { error = "El nombre debe tener al menos 2 caracteres." });
                user.NombreCompleto = valorLimpio;
                break;

            case nameof(EditarPerfilViewModel.Telefono):
                if (valorLimpio is { Length: > 20 })
                    return BadRequest(new { error = "El teléfono no puede superar 20 caracteres." });
                user.PhoneNumber = valorLimpio;
                break;

            case nameof(EditarPerfilViewModel.AcercaDe):
                if (valorLimpio is { Length: > ApplicationUser.AcercaDeMaximo })
                    return BadRequest(new { error = $"Máximo {ApplicationUser.AcercaDeMaximo} caracteres." });
                user.AcercaDe = valorLimpio;
                break;

            default:
                return BadRequest(new { error = "Campo no permitido." });
        }

        var result = await _users.UpdateAsync(user);
        if (!result.Succeeded)
            return BadRequest(new { error = result.Errors.FirstOrDefault()?.Description ?? "No se pudo guardar." });

        var perfil = await ObtenerAsync(ct);
        return Ok(new
        {
            valorMostrado = valorLimpio ?? "Sin completar",
            nombreVisible = perfil?.NombreVisible ?? user.UserName ?? ""
        });
    }

    [HttpGet("avatar")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Foto(CancellationToken ct)
    {
        var id = _users.GetUserId(User);
        var foto = await _db.Users.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new { u.AvatarBytes, u.AvatarMimeType })
            .FirstOrDefaultAsync(ct);

        if (foto?.AvatarBytes is null || foto.AvatarMimeType is null) return NotFound();

        Response.Headers.XContentTypeOptions = "nosniff";
        return File(foto.AvatarBytes, foto.AvatarMimeType);
    }

    private Task<PerfilDto?> ObtenerAsync(CancellationToken ct)
    {
        var id = _users.GetUserId(User);
        return _db.Users.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(PerfilDto.Proyeccion)
            .FirstOrDefaultAsync(ct);
    }

    private async Task<IActionResult> VolverAEditarAsync(EditarPerfilViewModel vm, CancellationToken ct)
    {
        vm.Actual = await ObtenerAsync(ct);
        return vm.Actual is null ? NotFound() : View(vm);
    }

    private static string? Limpiar(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}