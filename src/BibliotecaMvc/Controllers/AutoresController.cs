using BibliotecaMvc.Data;
using BibliotecaMvc.Models;
using BibliotecaMvc.Disponibilidad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaMvc.Controllers;

[Authorize(Roles = "Admin")]
[Route("autores")]
[ModuloDisponibilidad("autores", Nombre = "Autores")]
public class AutoresController : Controller
{
    private readonly ApplicationDbContext _db;
    public AutoresController(ApplicationDbContext db) => _db = db;

    [HttpGet("")]
    public async Task<IActionResult> Index() =>
        View(await _db.Autores.AsNoTracking().Include(a => a.Libros).OrderBy(a => a.Nombre).ToListAsync());

    [HttpGet("crear")]
    public IActionResult Create() => View(new Autor());

    [HttpPost("crear")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Nombre,Nacionalidad,FechaNacimiento")] Autor autor)
    {
        if (!ModelState.IsValid) return View(autor);
        _db.Autores.Add(autor);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Autor «{autor.Nombre}» creado.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id:int}/editar")]
    public async Task<IActionResult> Edit(int id)
    {
        var autor = await _db.Autores.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        return autor is null ? NotFound() : View(autor);
    }

    [HttpPost("{id:int}/editar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Nombre,Nacionalidad,FechaNacimiento")] Autor autor)
    {
        if (id != autor.Id) return BadRequest();
        if (!ModelState.IsValid) return View(autor);

        var existente = await _db.Autores.FirstOrDefaultAsync(a => a.Id == id);
        if (existente is null) return NotFound();

        existente.Nombre = autor.Nombre;
        existente.Nacionalidad = autor.Nacionalidad;
        existente.FechaNacimiento = autor.FechaNacimiento;
        await _db.SaveChangesAsync();

        TempData["Success"] = "Autor actualizado.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id:int}/eliminar")]
    public async Task<IActionResult> Delete(int id)
    {
        var autor = await _db.Autores.AsNoTracking().Include(a => a.Libros).FirstOrDefaultAsync(a => a.Id == id);
        return autor is null ? NotFound() : View(autor);
    }

    [HttpPost("{id:int}/eliminar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var autor = await _db.Autores.FirstOrDefaultAsync(a => a.Id == id);
        if (autor is null) return NotFound();

        if (await _db.Libros.AnyAsync(l => l.AutorId == id))
        {
            TempData["Error"] = "No se puede eliminar un autor que tiene libros asociados. Elimina o reasigna sus libros primero.";
            return RedirectToAction(nameof(Index));
        }

        _db.Autores.Remove(autor);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Autor «{autor.Nombre}» eliminado (archivado). Puedes restaurarlo desde la Papelera.";
        return RedirectToAction(nameof(Index));
    }
}
