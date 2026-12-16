using BibliotecaMvc.Data;
using BibliotecaMvc.Services;
using BibliotecaMvc.ViewModels;
using BibliotecaMvc.Disponibilidad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaMvc.Controllers;

[Authorize(Roles = "Admin")]
[Route("papelera")]
[ModuloDisponibilidad("papelera", Nombre = "Papelera")]
public class PapeleraController : Controller
{
    private readonly ILibroService _libros;
    private readonly ApplicationDbContext _db;

    public PapeleraController(ILibroService libros, ApplicationDbContext db)
        => (_libros, _db) = (libros, db);

    // GET
    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] string? tab)
    {
        var vm = new PapeleraViewModel
        {
            Libros = await _libros.ListDeletedAsync(),
            Autores = await _db.Autores.IgnoreQueryFilters().AsNoTracking()
                .Where(a => a.Eliminado)
                .OrderByDescending(a => a.EliminadoEn)
                .ToListAsync(),
            Tab = tab == "autores" ? "autores" : "libros"
        };
        return View(vm);
    }

    // POST
    [HttpPost("libros/{id:int}/restaurar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RestoreLibro(int id)
    {
        switch (await _libros.RestoreAsync(id))
        {
            case RestoreResult.NoEncontrado:
                return NotFound();
            case RestoreResult.IsbnDuplicado:
                TempData["Error"] = "No se puede restaurar: ya existe un libro activo con el mismo ISBN.";
                break;
            case RestoreResult.AutorEliminado:
                TempData["Error"] = "No se puede restaurar: el autor de este libro está eliminado. Restaura primero al autor (pestaña Autores).";
                break;
            default:
                TempData["Success"] = "Libro restaurado. Ya vuelve a aparecer en el catálogo.";
                break;
        }
        return RedirectToAction(nameof(Index), new { tab = "libros" });
    }

    // POST
    [HttpPost("autores/{id:int}/restaurar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RestoreAutor(int id)
    {
        var autor = await _db.Autores.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.Id == id && a.Eliminado);
        if (autor is null) return NotFound();

        autor.Eliminado = false;
        autor.EliminadoEn = null;
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Autor «{autor.Nombre}» restaurado.";
        return RedirectToAction(nameof(Index), new { tab = "autores" });
    }
}
