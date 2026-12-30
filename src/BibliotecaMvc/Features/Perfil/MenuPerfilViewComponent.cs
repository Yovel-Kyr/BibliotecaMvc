using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace BibliotecaMvc.Features.Perfil;

public class MenuPerfilViewComponent : ViewComponent
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly PerfilRepositorio _perfiles;

    public MenuPerfilViewComponent(UserManager<ApplicationUser> users, PerfilRepositorio perfiles)
        => (_users, _perfiles) = (users, perfiles);

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var id = _users.GetUserId(UserClaimsPrincipal);
        var perfil = await _perfiles.ObtenerAsync(id, HttpContext.RequestAborted);

        return perfil is null ? Content(string.Empty) : View(perfil);
    }
}