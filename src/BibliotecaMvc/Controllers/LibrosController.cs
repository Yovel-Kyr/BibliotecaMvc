using BibliotecaMvc.Disponibilidad;
using BibliotecaMvc.Models;
using BibliotecaMvc.Services;
using BibliotecaMvc.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaMvc.Controllers;

[Route("libros")]
[Authorize]
[ModuloDisponibilidad("libros", Nombre = "Libros")]
public class LibrosController : Controller
{
    private const int PageSize = 5;
    private readonly ILibroService _service;
    private readonly int _stockMinimoPorDefecto;

    public LibrosController(ILibroService service, IConfiguration config)
    {
        _service = service;
        _stockMinimoPorDefecto = config.StockMinimoPorDefecto();
    }

    private bool EsAdmin => User.IsInRole("Admin");

    private bool Visible(Libro? libro) => libro is not null && (EsAdmin || libro.Estado == EstadoRegistro.Activo);

    private void ValidarLimites(decimal? precio, int? stock, int stockMinimo)
    {
        if (precio.HasValue && precio.Value > 10m)
            ModelState.AddModelError(nameof(LibroFormViewModel.Precio), "El precio no puede ser mayor a $10.00.");

        if (stock.HasValue && stock.Value > stockMinimo)
            ModelState.AddModelError(nameof(LibroFormViewModel.Stock),
                $"El stock {stock.Value} no puede ser mayor al stock mínimo {stockMinimo}.");
    }

    private static LibroFormViewModel MapearAForm(Libro libro, EstadoRegistro estadoOverride) => new()
    {
        Id = libro.Id,
        Titulo = libro.Titulo,
        Isbn = libro.Isbn,
        AnioPublicacion = libro.AnioPublicacion,
        Precio = libro.Precio,
        Stock = libro.Stock,
        StockMinimo = libro.StockMinimo,
        AutorId = libro.AutorId,
        Estado = estadoOverride
    };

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
        View(new LibroFormViewModel
        {
            StockMinimo = _stockMinimoPorDefecto,
            Autores = await _service.AutoresSelectListAsync()
        });

    // POST
    [HttpPost("crear")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(LibroFormViewModel vm)
    {
        
        if (!EsAdmin) vm.StockMinimo = _stockMinimoPorDefecto;
        vm.StockMinimo ??= _stockMinimoPorDefecto;

        foreach (var (campo, mensaje) in await _service.ValidateBusinessRulesAsync(vm, null))
            ModelState.AddModelError(campo, mensaje);

        ValidarLimites(vm.Precio, vm.Stock, vm.StockMinimo.Value);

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

        var vm = MapearAForm(libro!, libro!.Estado);
        vm.Autores = await _service.AutoresSelectListAsync(libro.AutorId);
        return View(vm);
    }

    // POST
    [HttpPost("{id:int}/editar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, LibroFormViewModel vm)
    {
        if (id != vm.Id) return BadRequest();

        var actual = await _service.GetAsync(id);
        if (!Visible(actual)) return NotFound();

        
        vm.Estado = actual!.Estado;
        if (!EsAdmin) vm.StockMinimo = actual.StockMinimo;

        foreach (var (campo, mensaje) in await _service.ValidateBusinessRulesAsync(vm, id))
            ModelState.AddModelError(campo, mensaje);

        ValidarLimites(vm.Precio, vm.Stock, vm.StockMinimo ?? actual.StockMinimo);

        if (!ModelState.IsValid)
        {
            vm.Autores = await _service.AutoresSelectListAsync(vm.AutorId);
            return View(vm);
        }

        if (!await _service.UpdateAsync(id, vm)) return NotFound();

        TempData["Success"] = "Libro actualizado correctamente.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // POST
    [Authorize(Roles = "Admin")]
    [HttpPost("{id:int}/activar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Activar(int id)
    {
        try
        {
            if (await _service.ActivarAsync(id))
                TempData["Success"] = "Operación completada.";
            else
                TempData["Warning"] = "No se pudo completar la acción.";
        }
        catch (DbUpdateException ex)
        {
            TempData["Error"] = $"No se pudo activar: {ex.GetBaseException().Message}";
        }
        return RedirectToAction(nameof(Index));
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

        TempData["Success"] = "Operación completada.";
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