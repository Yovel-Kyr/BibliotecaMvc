using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BibliotecaMvc.Features.Papelera;

[Authorize(Roles = "Admin")]
[Route("papelera")]
[ModuloDisponibilidad("papelera", Nombre = "Papelera")]
public class PapeleraController : Controller
{
    private readonly ILibroService _libros;
    private readonly IAutorService _autores;

    public PapeleraController(ILibroService libros, IAutorService autores)
        => (_libros, _autores) = (libros, autores);

    // GET
    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] string? tab)
    {
        var vm = new PapeleraViewModel
        {
            Libros = await _libros.ListDeletedAsync(),
            Autores = await _autores.ListarEliminadosAsync(),
            Tab = tab == "autores" ? "autores" : "libros"
        };
        return View(vm);
    }

    // POST
    [Authorize(Roles = "Admin")]
    [HttpPost("libros/{id:int}/restaurar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RestoreLibro(int id)
    {
        switch (await _libros.RestoreAsync(id))
        {
            case RestoreResult.NoEncontrado:
                return NotFound();
            case RestoreResult.IsbnDuplicado:
                TempData["Error"] = "No se puede restaurar el libro porque ya existe otro libro con el mismo ISBN.";
                break;
            case RestoreResult.AutorEliminado:
                TempData["Error"] = "No se puede restaurar este libro porque el autor de este libro está eliminado. Restaura primero al autor del libro.";
                break;
            case RestoreResult.AutorInactivo:
                TempData["Error"] = "No se puede restaurar este libro porque el autor de este libro está inactivo. Actívalo primero desde Autores.";
                break;
            default:
                TempData["Success"] = "Libro restaurado correctamente.";
                break;
        }
        return RedirectToAction(nameof(Index), new { tab = "libros" });
    }

    // POST
    [Authorize(Roles = "Admin")]
    [HttpPost("autores/{id:int}/restaurar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RestoreAutor(int id)
    {
        var nombre = await _autores.RestaurarAsync(id);
        if (nombre is null) return NotFound();

        TempData["Success"] = $"Autor «{nombre}» restaurado correctamente.";
        return RedirectToAction(nameof(Index), new { tab = "autores" });
    }

    // POST
    [Authorize(Roles = "Admin")]
    [HttpPost("libros/{id:int}/eliminar-permanente")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteLibroPermanente(int id)
    {
        var libro = (await _libros.ListDeletedAsync()).FirstOrDefault(l => l.Id == id);
        if (libro is null || !await _libros.EliminarPermanenteAsync(id)) return NotFound();

        TempData["Success"] = $"Libro «{libro.Titulo}» eliminado permanentemente.";
        return RedirectToAction(nameof(Index), new { tab = "libros" });
    }

    // POST
    [Authorize(Roles = "Admin")]
    [HttpPost("autores/{id:int}/eliminar-permanente")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAutorPermanente(int id)
    {
        var (nombre, borrado) = await _autores.EliminarPermanenteAsync(id);
        if (nombre is null) return NotFound();

        if (borrado)
            TempData["Success"] = $"Autor «{nombre}» eliminado permanentemente.";
        else
            TempData["Error"] = $"No se puede eliminar permanentemente a «{nombre}» porque tiene libros asociados.";

        return RedirectToAction(nameof(Index), new { tab = "autores" });
    }
}
