using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace BibliotecaMvc.Features.Autores;

[Authorize(Roles = "User,Admin")]
[Route("autores")]
[ModuloDisponibilidad("autores", Nombre = "Autores")]
public class AutoresController : Controller
{
    private readonly IAutorService _autores;
    public AutoresController(IAutorService autores) => _autores = autores;

    private bool EsAdmin => User.IsInRole("Admin");

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        return View(await _autores.ListarAsync(soloActivos: !EsAdmin));
    }

    [HttpGet("crear")]
    public IActionResult Create() => this.Formulario("_AutorEditor", new Autor());

    [HttpPost("crear")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Nombre,Nacionalidad,FechaNacimiento")] Autor autor)
    {
        if (!ModelState.IsValid) return this.Formulario("_AutorEditor", autor);
        await _autores.CrearAsync(autor);
        TempData["Success"] = $"Autor «{autor.Nombre}» creado.";
        return this.Guardado(RedirectToAction(nameof(Index)));
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("{id:int}/editar")]
    public async Task<IActionResult> Edit(int id)
    {
        var autor = await _autores.ObtenerAsync(id);
        return autor is null ? NotFound() : this.Formulario("_AutorEditor", autor);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("{id:int}/editar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Nombre,Nacionalidad,FechaNacimiento")] Autor autor)
    {
        if (id != autor.Id) return BadRequest();

        var existente = await _autores.ObtenerAsync(id);
        if (existente is null) return NotFound();

        // El estado no se modifica desde Editar; siempre se conserva el actual.
        autor.Estado = existente.Estado;

        if (!ModelState.IsValid) return this.Formulario("_AutorEditor", autor);

        if (!await _autores.ActualizarAsync(id, autor.Nombre, autor.Nacionalidad, autor.FechaNacimiento))
            return NotFound();

        TempData["Success"] = "Autor actualizado.";
        return this.Guardado(RedirectToAction(nameof(Index)));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("{id:int}/activar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Activar(int id)
    {
        try
        {
            switch (await _autores.ActivarAsync(id))
            {
                case null: return NotFound();
                case false: TempData["Warning"] = "El autor ya está activo."; break;
                default: TempData["Success"] = "Operación completada."; break;
            }
        }
        catch (SqlException ex)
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

        var resumen = await _autores.EliminarAsync(ids);
        var omitidos = resumen.Omitidos;

        if (resumen.MensajeExito() is { } ok) TempData["Success"] = ok;
        if (omitidos > 0)
            TempData["Warning"] = $"{omitidos} autor(es) omitido(s): tienen libros asociados. Elimina o reasigna sus libros primero.";
        if (!resumen.HayCambios && omitidos == 0)
            TempData["Warning"] = "No se encontraron los autores seleccionados.";

        return RedirectToAction(nameof(Index));
    }
}