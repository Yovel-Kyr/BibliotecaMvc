using BibliotecaMvc.Disponibilidad;
using BibliotecaMvc.Models;
using BibliotecaMvc.Services;
using BibliotecaMvc.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BibliotecaMvc.Controllers;

public record LibroDto(int Id, string Titulo, string Isbn, int AnioPublicacion, decimal Precio, int Stock, int StockMinimo, int AutorId, string Autor, EstadoRegistro Estado);

[ApiController]
[Route("api/libros")]
[Authorize]
[ModuloDisponibilidad("libros", Nombre = "Libros")]
public class LibrosApiController : ControllerBase
{
    private readonly ILibroService _service;
    private readonly int _stockMinimoPorDefecto;
    private readonly IConfiguracionCatalogoService _catalogo;

    public LibrosApiController(ILibroService service, IConfiguration config, IConfiguracionCatalogoService catalogo)
    {
        _service = service;
        _catalogo = catalogo;
        _stockMinimoPorDefecto = config.StockMinimoPorDefecto();
    }

    private bool EsAdmin => User.IsInRole("Admin");

    private static LibroDto ToDto(Libro l) =>
        new(l.Id, l.Titulo, l.Isbn, l.AnioPublicacion, l.Precio, l.Stock, l.StockMinimo, l.AutorId, l.Autor?.Nombre ?? "", l.Estado);

    private async Task ValidarLimitesAsync(LibroInput input, int stockMinimo)
    {
        var precioMaximo = await _catalogo.ObtenerPrecioMaximoAsync(HttpContext.RequestAborted);
        if (input.Precio > precioMaximo)
            ModelState.AddModelError(nameof(LibroInput.Precio),
                $"El precio no puede ser mayor a ${precioMaximo:0.00}.");

        if (input.Stock > stockMinimo)
            ModelState.AddModelError(nameof(LibroInput.Stock),
                $"El stock ({input.Stock}) no puede ser mayor al stock mínimo ({stockMinimo}).");
    }

    // GET
    [AllowAnonymous]
    [HttpGet]
    public async Task<ActionResult<object>> List([FromQuery] string? q, [FromQuery] int? autorId,
        [FromQuery] string? orden, [FromQuery] int pagina = 1, [FromQuery] int tamano = 10)
    {
        var r = await _service.ListAsync(new LibroQuery(q, autorId, orden, pagina, tamano, SoloActivos: !EsAdmin));
        return Ok(new { r.PageIndex, r.TotalPages, r.TotalCount, items = r.Items.Select(ToDto) });
    }

    // GET
    [AllowAnonymous]
    [HttpGet("{id:int}", Name = "GetLibro")]
    public async Task<ActionResult<LibroDto>> Get(int id)
    {
        var libro = await _service.GetAsync(id);
        return libro is null || (!EsAdmin && libro.Estado != EstadoRegistro.Activo) ? NotFound() : Ok(ToDto(libro));
    }

    // POST
    [HttpPost]
    public async Task<ActionResult<LibroDto>> Create(LibroInput input)
    {
        if (!EsAdmin) input.StockMinimo = null;
        input.StockMinimo ??= _stockMinimoPorDefecto;

        var errors = await _service.ValidateBusinessRulesAsync(input, null);
        foreach (var (k, v) in errors) ModelState.AddModelError(k, v);
        await ValidarLimitesAsync(input, input.StockMinimo.Value);

        if (!ModelState.IsValid)
            return ValidationProblem(title: "Uno o más campos no son válidos.", modelStateDictionary: ModelState); // 400 application/problem+json

        var libro = await _service.CreateAsync(input);
        var creado = await _service.GetAsync(libro.Id);
        return CreatedAtRoute("GetLibro", new { id = libro.Id }, ToDto(creado!));
    }

    // PUT
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, LibroInput input)
    {
        var actual = await _service.GetAsync(id);
        if (actual is null) return NotFound();

        if (!EsAdmin)
        {
            input.Estado = null;
            input.StockMinimo = null;
            if (actual.Estado != EstadoRegistro.Activo) return NotFound();
        }

        var errors = await _service.ValidateBusinessRulesAsync(input, id);
        foreach (var (k, v) in errors) ModelState.AddModelError(k, v);
        await ValidarLimitesAsync(input, input.StockMinimo ?? actual.StockMinimo);

        if (!ModelState.IsValid)
            return ValidationProblem(title: "Uno o más campos no son válidos.", modelStateDictionary: ModelState);

        return await _service.UpdateAsync(id, input) ? NoContent() : NotFound();
    }

    // DELETE
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id) =>
        await _service.DeleteAsync(id) ? NoContent() : NotFound();
}