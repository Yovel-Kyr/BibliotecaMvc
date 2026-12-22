using System.Text.Json;
using BibliotecaMvc.Disponibilidad;
using BibliotecaMvc.Models;
using BibliotecaMvc.Services;
using BibliotecaMvc.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BibliotecaMvc.Controllers;

[Route("libros")]
[Authorize]
[ModuloDisponibilidad("libros", Nombre = "Libros")]
public class LibrosController : Controller
{
    private const int PageSize = 5;
    private const int StockMinimoDefault = 10;
    private readonly ILibroService _service;
    private readonly string _rutaStockMinimo;

    public LibrosController(ILibroService service, IWebHostEnvironment env)
    {
        _service = service;
        var dir = Path.Combine(env.ContentRootPath, "App_Data");
        Directory.CreateDirectory(dir);
        _rutaStockMinimo = Path.Combine(dir, "stock-minimo.json");
    }

    private bool EsAdmin => User.IsInRole("Admin");

    private bool Visible(Libro? libro) => libro is not null && (EsAdmin || libro.Estado == EstadoRegistro.Activo);

    private bool EsPeticionAjax =>
        string.Equals(Request.Headers.XRequestedWith, "XMLHttpRequest", StringComparison.OrdinalIgnoreCase) ||
        Request.Headers.Accept.ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase);

    private int ObtenerStockMinimo()
    {
        if (!System.IO.File.Exists(_rutaStockMinimo)) return StockMinimoDefault;
        try
        {
            var json = System.IO.File.ReadAllText(_rutaStockMinimo);
            var doc = JsonSerializer.Deserialize<StockMinimoConfig>(json);
            return doc is { StockMinimo: >= 0 } ? doc.StockMinimo : StockMinimoDefault;
        }
        catch
        {
            return StockMinimoDefault;
        }
    }

    private async Task GuardarStockMinimoAsync(int valor)
    {
        var limpio = Math.Max(0, valor);
        var json = JsonSerializer.Serialize(new StockMinimoConfig(limpio, DateTime.UtcNow));
        await System.IO.File.WriteAllTextAsync(_rutaStockMinimo, json);
    }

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
    public async Task<IActionResult> Create()
    {
        ViewBag.StockMinimo = ObtenerStockMinimo();
        return View(new LibroFormViewModel { Autores = await _service.AutoresSelectListAsync() });
    }

    // POST
    [HttpPost("crear")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(LibroFormViewModel vm)
    {
        var stockMinimo = ObtenerStockMinimo();

        foreach (var (campo, mensaje) in await _service.ValidateBusinessRulesAsync(vm, null))
            ModelState.AddModelError(campo, mensaje);

        ValidarLimites(vm.Precio, vm.Stock, stockMinimo);

        if (!ModelState.IsValid)
        {
            ViewBag.StockMinimo = stockMinimo;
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

        ViewBag.StockMinimo = ObtenerStockMinimo();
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

        // El estado no se modifica desde Editar; siempre se conserva el actual.
        vm.Estado = actual!.Estado;

        var stockMinimo = ObtenerStockMinimo();

        foreach (var (campo, mensaje) in await _service.ValidateBusinessRulesAsync(vm, id))
            ModelState.AddModelError(campo, mensaje);

        ValidarLimites(vm.Precio, vm.Stock, stockMinimo);

        if (!ModelState.IsValid)
        {
            ViewBag.StockMinimo = stockMinimo;
            vm.Autores = await _service.AutoresSelectListAsync(vm.AutorId);
            return View(vm);
        }

        if (!await _service.UpdateAsync(id, vm)) return NotFound();

        TempData["Success"] = "Libro actualizado correctamente.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // POST: Solo disponible/válida cuando el libro está Inactivo
    [Authorize(Roles = "Admin")]
    [HttpPost("{id:int}/activar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Activar(int id)
    {
        var libro = await _service.GetAsync(id);
        if (libro is null) return NotFound();

        if (libro.Estado != EstadoRegistro.Inactivo)
        {
            TempData["Warning"] = "No se pudo completar la acción.";
            return RedirectToAction(nameof(Index));
        }

        var vm = MapearAForm(libro, EstadoRegistro.Activo);
        if (!await _service.UpdateAsync(id, vm)) return NotFound();

        TempData["Success"] = "Operación completada.";
        return RedirectToAction(nameof(Index));
    }

    // POST
    [Authorize(Roles = "Admin")]
    [HttpPost("stock-minimo")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ActualizarStockMinimo(int stockMinimo, string? returnUrl = null)
    {
        if (stockMinimo < 0)
        {
            if (EsPeticionAjax)
                return BadRequest(new { message = "El stock mínimo no puede ser negativo." });

            TempData["Warning"] = "El stock mínimo no puede ser negativo.";
        }
        else
        {
            await GuardarStockMinimoAsync(stockMinimo);
            if (EsPeticionAjax)
                return Ok(new { stockMinimo });

            TempData["Success"] = $"Stock mínimo actualizado a {stockMinimo}.";
        }

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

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

    private sealed record StockMinimoConfig(int StockMinimo, DateTime ActualizadoEn);
}