using BibliotecaMvc.Models;
using BibliotecaMvc.Services;
using BibliotecaMvc.ViewModels;
using BibliotecaMvc.Disponibilidad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BibliotecaMvc.Controllers;

[Route("libros")]
[Authorize]
[ModuloDisponibilidad("libros", Nombre = "Libros")]
public class LibrosController : Controller
{
    private const int PageSize = 5;
    private readonly ILibroService _service;

    public LibrosController(ILibroService service) => _service = service;

    private bool EsAdmin => User.IsInRole("Admin");

    // El público solo ve libros Activos; el Admin ve también los Inactivos.
    private bool Visible(Libro? libro) => libro is not null && (EsAdmin || libro.Estado == EstadoRegistro.Activo);

    // GET
    [AllowAnonymous]
    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery] string? q, [FromQuery] int? autorId,
        [FromQuery] string? orden, [FromQuery] int pagina = 1)
    {
        var resultado = await _service.ListAsync(new LibroQuery(q, autorId, orden, pagina, PageSize, SoloActivos: !EsAdmin));
        return View(new LibroIndexViewModel
        {
            Resultado = resultado,
            Q = q,
            AutorId = autorId,
            Orden = orden,
            Autores = await _service.AutoresSelectListAsync(autorId, soloActivos: !EsAdmin)
        });
    }

    // GET
    [AllowAnonymous]
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var libro = await _service.GetAsync(id);
        return Visible(libro) ? View(libro) : NotFound();
    }

    // GET
    [HttpGet("crear")]
    public async Task<IActionResult> Create() =>
        View(new LibroFormViewModel { Autores = await _service.AutoresSelectListAsync() });

    // POST
    [HttpPost("crear")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(LibroFormViewModel vm)
    {
        foreach (var (campo, mensaje) in await _service.ValidateBusinessRulesAsync(vm, null))
            ModelState.AddModelError(campo, mensaje);

        if (!ModelState.IsValid)
        {
            vm.Autores = await _service.AutoresSelectListAsync(vm.AutorId);
            return View(vm);
        }

        var libro = await _service.CreateAsync(vm);
        TempData["Success"] = $"Libro «{libro.Titulo}» creado correctamente.";
        return RedirectToAction(nameof(Details), new { id = libro.Id });
    }

    // GET
    [HttpGet("{id:int}/editar")]
    public async Task<IActionResult> Edit(int id)
    {
        var libro = await _service.GetAsync(id);
        if (!Visible(libro)) return NotFound();

        return View(new LibroFormViewModel
        {
            Id = libro!.Id,
            Titulo = libro.Titulo,
            Isbn = libro.Isbn,
            AnioPublicacion = libro.AnioPublicacion,
            Precio = libro.Precio,
            Stock = libro.Stock,
            AutorId = libro.AutorId,
            Estado = libro.Estado,
            Autores = await _service.AutoresSelectListAsync(libro.AutorId)
        });
    }

    // POST
    [HttpPost("{id:int}/editar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, LibroFormViewModel vm)
    {
        if (id != vm.Id) return BadRequest(); // 400: la ruta y el body no coinciden

        if (!Visible(await _service.GetAsync(id))) return NotFound();

        // Solo el Admin puede cambiar entre Activo e Inactivo.
        if (!EsAdmin) vm.Estado = null;

        foreach (var (campo, mensaje) in await _service.ValidateBusinessRulesAsync(vm, id))
            ModelState.AddModelError(campo, mensaje);

        if (!ModelState.IsValid)
        {
            vm.Autores = await _service.AutoresSelectListAsync(vm.AutorId);
            return View(vm);
        }

        if (!await _service.UpdateAsync(id, vm)) return NotFound();

        TempData["Success"] = "Libro actualizado correctamente.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // GET
    [Authorize(Roles = "Admin")]
    [HttpGet("{id:int}/eliminar")]
    public async Task<IActionResult> Delete(int id)
    {
        var libro = await _service.GetAsync(id);
        return libro is null ? NotFound() : View(libro);
    }

    // POST
    [Authorize(Roles = "Admin")]
    [HttpPost("{id:int}/eliminar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var r = await _service.DeleteManyAsync(new[] { id });
        if (r.NoEncontrados > 0) return NotFound();

        TempData["Success"] = r.Eliminados > 0
            ? "Libro enviado a la Papelera. Puedes restaurarlo desde allí."
            : "Libro marcado como Inactivo. Elimínalo de nuevo para enviarlo a la Papelera.";
        return RedirectToAction(nameof(Index));
    }

    // POST
    [Authorize(Roles = "Admin")]
    [HttpPost("eliminar-seleccionados")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSelected(EliminarSeleccionadosInput input)
    {
        if (input.Ids.Count == 0)
        {
            TempData["Warning"] = "Selecciona al menos un libro.";
            return RedirectToAction(nameof(Index));
        }

        var resumen = await _service.DeleteManyAsync(input.Ids);
        if (resumen.MensajeExito() is { } ok) TempData["Success"] = ok;
        else TempData["Warning"] = "No se encontraron los libros seleccionados.";
        return RedirectToAction(nameof(Index));
    }
}