using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace BibliotecaMvc.Features.Perfil;

[Route("perfil")]
[Authorize]
[SinRestriccionHoraria]
public class PerfilController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly PerfilRepositorio _perfiles;

    private readonly IJwtCookieService _cookie;

    public PerfilController(UserManager<ApplicationUser> users, PerfilRepositorio perfiles, IJwtCookieService cookie)
        => (_users, _perfiles, _cookie) = (users, perfiles, cookie);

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

        return this.Formulario("_PerfilEditor", new EditarPerfilViewModel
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

        if (!await _perfiles.GuardarAsync(user, ct))
        {
            ModelState.AddModelError(string.Empty, "El perfil cambió en otra sesión. Vuelve a intentarlo.");
            return await VolverAEditarAsync(vm, ct);
        }

        await _cookie.RenovarAsync(HttpContext, user);
        TempData["Success"] = "Perfil actualizado.";
        return this.Guardado(RedirectToAction(nameof(Index)));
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

        if (!await _perfiles.GuardarAsync(user, ct))
            return BadRequest(new { error = "No se pudo guardar. Recarga e inténtalo de nuevo." });

        await _cookie.RenovarAsync(HttpContext, user);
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
        if (await _perfiles.ObtenerFotoAsync(id, ct) is not { } foto) return NotFound();

        Response.Headers.XContentTypeOptions = "nosniff";
        return File(foto.Bytes, foto.Mime);
    }

    private Task<PerfilDto?> ObtenerAsync(CancellationToken ct) =>
        _perfiles.ObtenerAsync(_users.GetUserId(User), ct);

    private async Task<IActionResult> VolverAEditarAsync(EditarPerfilViewModel vm, CancellationToken ct)
    {
        vm.Actual = await ObtenerAsync(ct);
        return vm.Actual is null ? NotFound() : this.Formulario("_PerfilEditor", vm);
    }

    private static string? Limpiar(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}