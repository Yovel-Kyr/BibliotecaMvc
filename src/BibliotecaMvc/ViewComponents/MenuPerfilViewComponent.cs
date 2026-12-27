using BibliotecaMvc.Data;
using BibliotecaMvc.Models;
using BibliotecaMvc.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaMvc.ViewComponents;

public class MenuPerfilViewComponent : ViewComponent
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly ApplicationDbContext _db;

    public MenuPerfilViewComponent(UserManager<ApplicationUser> users, ApplicationDbContext db)
        => (_users, _db) = (users, db);

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var id = _users.GetUserId(UserClaimsPrincipal);
        var perfil = await _db.Users.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(PerfilDto.Proyeccion)
            .FirstOrDefaultAsync(HttpContext.RequestAborted);

        return perfil is null ? Content(string.Empty) : View(perfil);
    }
}