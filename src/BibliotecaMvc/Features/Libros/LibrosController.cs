using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Data.SqlClient;

namespace BibliotecaMvc.Features.Libros;

[Route("libros")]
[Authorize]
[ModuloDisponibilidad("libros", Nombre = "Libros")]
public class LibrosController : Controller
{
    private const int PageSize = 5;
    private readonly ILibroService _service;
    private readonly int _stockMinimoPorDefecto;
    private readonly IConfiguracionCatalogoService _catalogo;

    public LibrosController(ILibroService service, IConfiguration config, IConfiguracionCatalogoService catalogo)
    {
        _service = service;
        _catalogo = catalogo;
        _stockMinimoPorDefecto = config.StockMinimoPorDefecto();
    }

    private bool EsAdmin => User.IsInRole("Admin");

    private bool Visible(Libro? libro) => libro is not null && (EsAdmin || libro.Estado == EstadoRegistro.Activo);

    // Guarda el nuevo tope (solo Admin) y deja en el ViewModel el valor vigente.
    // Devuelve true si se actualizó la configuración en BD.
    private async Task<bool> AplicarPrecioMaximoAsync(LibroFormViewModel vm)
    {
        const string campo = nameof(LibroFormViewModel.PrecioMaximo);
        var vigente = await _catalogo.ObtenerPrecioMaximoAsync(HttpContext.RequestAborted);
        var actualizado = false;

        if (!EsAdmin)
        {
            // Se descarta el valor enviado y también sus errores de validación.
            ModelState.Remove(campo);
            vm.PrecioMaximo = null;
        }
        else if (ModelState.GetFieldValidationState(campo) != ModelValidationState.Invalid)
        {
            if (vm.PrecioMaximo is not { } nuevo)
            {
                // Campo vacío o ausente: se conserva el actual.
                ModelState.Remove(campo);
                vm.PrecioMaximo = vigente;
            }
            else if (decimal.Round(nuevo, 2) != nuevo)
            {
                ModelState.AddModelError(campo, "Use como máximo 2 decimales.");
            }
            else if (nuevo != vigente)
            {
                // El servicio persiste en BD y refresca IMemoryCache.
                await _catalogo.ActualizarPrecioMaximoAsync(nuevo, HttpContext.RequestAborted);
                vigente = nuevo;
                actualizado = true;
            }
        }

        vm.PrecioMaximoVigente = vigente;
        return actualizado;
    }

    private void AvisarTopeSinGuardarLibro(bool topeActualizado, decimal precioMaximo)
    {
        if (topeActualizado)
            TempData["Warning"] = $"El precio máximo se actualizó a ${precioMaximo:0.00}, pero el libro todavía no se ha guardado.";
    }

    private void ValidarLimites(decimal? precio, int? stock, int stockMinimo, decimal precioMaximo)
    {
        if (precio.HasValue && precio.Value > precioMaximo)
            ModelState.AddModelError(nameof(LibroFormViewModel.Precio),
                $"El precio no puede ser mayor a ${precioMaximo:0.00}.");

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
    public async Task<IActionResult> Create()
    {
        var precioMaximo = await _catalogo.ObtenerPrecioMaximoAsync(HttpContext.RequestAborted);
        return this.Formulario("_LibroEditor", new LibroFormViewModel
        {
            StockMinimo = _stockMinimoPorDefecto,
            PrecioMaximo = precioMaximo,
            PrecioMaximoVigente = precioMaximo,
            Autores = await _service.AutoresSelectListAsync()
        });
    }

    // POST
    [HttpPost("crear")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(LibroFormViewModel vm)
    {
        if (!EsAdmin) vm.StockMinimo = _stockMinimoPorDefecto;
        vm.StockMinimo ??= _stockMinimoPorDefecto;

        // Antes de validar Precio, para que el nuevo tope aplique en este mismo guardado.
        var topeActualizado = await AplicarPrecioMaximoAsync(vm);

        foreach (var (campo, mensaje) in await _service.ValidateBusinessRulesAsync(vm, null))
            ModelState.AddModelError(campo, mensaje);

        ValidarLimites(vm.Precio, vm.Stock, vm.StockMinimo.Value, vm.PrecioMaximoVigente);

        if (!ModelState.IsValid)
        {
            AvisarTopeSinGuardarLibro(topeActualizado, vm.PrecioMaximoVigente);
            vm.Autores = await _service.AutoresSelectListAsync(vm.AutorId);
            return this.Formulario("_LibroEditor", vm);
        }

        var libro = await _service.CreateAsync(vm);
        TempData["Success"] = $"Libro «{libro.Titulo}» creado correctamente."
            + (topeActualizado ? $" Precio máximo actualizado a ${vm.PrecioMaximoVigente:0.00}." : "");
        return this.Guardado(RedirectToAction(nameof(Details), new { id = libro.Id }));
    }

    // GET
    [HttpGet("{id:int}/editar")]
    public async Task<IActionResult> Edit(int id)
    {
        var libro = await _service.GetAsync(id);
        if (!Visible(libro)) return NotFound();

        var vm = MapearAForm(libro!, libro!.Estado);
        vm.Autores = await _service.AutoresSelectListAsync(libro.AutorId);
        vm.PrecioMaximoVigente = await _catalogo.ObtenerPrecioMaximoAsync(HttpContext.RequestAborted);
        vm.PrecioMaximo = vm.PrecioMaximoVigente;
        return this.Formulario("_LibroEditor", vm);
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

        // Antes de validar Precio, para que el nuevo tope aplique en este mismo guardado.
        var topeActualizado = await AplicarPrecioMaximoAsync(vm);

        foreach (var (campo, mensaje) in await _service.ValidateBusinessRulesAsync(vm, id))
            ModelState.AddModelError(campo, mensaje);

        ValidarLimites(vm.Precio, vm.Stock, vm.StockMinimo ?? actual.StockMinimo, vm.PrecioMaximoVigente);

        if (!ModelState.IsValid)
        {
            AvisarTopeSinGuardarLibro(topeActualizado, vm.PrecioMaximoVigente);
            vm.Autores = await _service.AutoresSelectListAsync(vm.AutorId);
            return this.Formulario("_LibroEditor", vm);
        }

        if (!await _service.UpdateAsync(id, vm)) return NotFound();

        TempData["Success"] = "Libro actualizado correctamente."
            + (topeActualizado ? $" Precio máximo actualizado a ${vm.PrecioMaximoVigente:0.00}." : "");
        return this.Guardado(RedirectToAction(nameof(Details), new { id }));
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
        catch (SqlException ex)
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