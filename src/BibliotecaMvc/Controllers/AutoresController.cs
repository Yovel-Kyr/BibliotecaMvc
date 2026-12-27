using BibliotecaMvc.Data;
using BibliotecaMvc.Disponibilidad;
using BibliotecaMvc.Models;
using BibliotecaMvc.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaMvc.Controllers;

[Authorize(Roles = "User,Admin")]
[Route("autores")]
[ModuloDisponibilidad("autores", Nombre = "Autores")]
public class AutoresController : Controller
{
    private readonly ApplicationDbContext _db;
    public AutoresController(ApplicationDbContext db) => _db = db;

    private bool EsAdmin => User.IsInRole("Admin");

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var query = _db.Autores.AsNoTracking().AsQueryable();

        if (!EsAdmin)
            query = query.Where(a => a.Estado == EstadoRegistro.Activo);

        var autores = await query
            .Include(a => a.Libros.Where(l => EsAdmin || l.Estado == EstadoRegistro.Activo))
            .OrderBy(a => a.Nombre)
            .ToListAsync();

        return View(autores);
    }

    [HttpGet("crear")]
    public IActionResult Create() => View(new Autor());

    [HttpPost("crear")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Nombre,Nacionalidad,FechaNacimiento")] Autor autor)
    {
        if (!ModelState.IsValid) return View(autor);
        autor.Estado = EstadoRegistro.Activo;
        _db.Autores.Add(autor);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Autor «{autor.Nombre}» creado.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("{id:int}/editar")]
    public async Task<IActionResult> Edit(int id)
    {
        var autor = await _db.Autores.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        return autor is null ? NotFound() : View(autor);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("{id:int}/editar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Nombre,Nacionalidad,FechaNacimiento")] Autor autor)
    {
        if (id != autor.Id) return BadRequest();

        var existente = await _db.Autores.FirstOrDefaultAsync(a => a.Id == id);
        if (existente is null) return NotFound();

        // El estado no se modifica desde Editar; siempre se conserva el actual.
        autor.Estado = existente.Estado;

        if (!ModelState.IsValid) return View(autor);

        existente.Nombre = autor.Nombre;
        existente.Nacionalidad = autor.Nacionalidad;
        existente.FechaNacimiento = autor.FechaNacimiento;
        await _db.SaveChangesAsync();

        TempData["Success"] = "Autor actualizado.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("{id:int}/activar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Activar(int id)
    {
        var autor = await _db.Autores.FirstOrDefaultAsync(a => a.Id == id);
        if (autor is null) return NotFound();

        if (autor.Estado != EstadoRegistro.Inactivo)
        {
            TempData["Warning"] = "El autor ya está activo.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            autor.Estado = EstadoRegistro.Activo;
            await _db.SaveChangesAsync();
            TempData["Success"] = "Operación completada.";
        }
        catch (DbUpdateException ex)
        {
            TempData["Error"] = $"No se pudo activar: {ex.GetBaseException().Message}";
        }
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("eliminar-seleccionados")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSelected(EliminarSeleccionadosInput input)
    {
        var ids = input.Ids.Distinct().ToList();
        if (ids.Count == 0)
        {
            TempData["Warning"] = "Selecciona al menos un autor.";
            return RedirectToAction(nameof(Index));
        }

        var autores = await _db.Autores.Include(a => a.Libros).Where(a => ids.Contains(a.Id)).ToListAsync();

        int inactivados = 0, eliminados = 0, omitidos = 0;
        foreach (var autor in autores)
        {
            if (autor.Estado == EstadoRegistro.Activo)
            {
                autor.Estado = EstadoRegistro.Inactivo;
                inactivados++;
            }
            else if (autor.Libros.Count > 0)
            {
                omitidos++;
            }
            else
            {
                _db.Autores.Remove(autor);
                eliminados++;
            }
        }

        await _db.SaveChangesAsync();

        var resumen = new ResumenEliminacion(inactivados, eliminados, ids.Count - autores.Count, omitidos);
        if (resumen.MensajeExito() is { } ok) TempData["Success"] = ok;
        if (omitidos > 0)
            TempData["Warning"] = $"{omitidos} autor(es) omitido(s): tienen libros asociados. Elimina o reasigna sus libros primero.";
        if (!resumen.HayCambios && omitidos == 0)
            TempData["Warning"] = "No se encontraron los autores seleccionados.";

        return RedirectToAction(nameof(Index));
    }
}