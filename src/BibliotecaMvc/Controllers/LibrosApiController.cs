using BibliotecaMvc.Models;
using BibliotecaMvc.Services;
using BibliotecaMvc.ViewModels;
using BibliotecaMvc.Disponibilidad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BibliotecaMvc.Controllers;

public record LibroDto(int Id, string Titulo, string Isbn, int AnioPublicacion, decimal Precio, int Stock, int AutorId, string Autor, EstadoRegistro Estado);

[ApiController]
[Route("api/libros")]
[Authorize]
[ModuloDisponibilidad("libros", Nombre = "Libros")]
public class LibrosApiController : ControllerBase
{
    private readonly ILibroService _service;
    public LibrosApiController(ILibroService service) => _service = service;

    private bool EsAdmin => User.IsInRole("Admin");

    private static LibroDto ToDto(Libro l) =>
        new(l.Id, l.Titulo, l.Isbn, l.AnioPublicacion, l.Precio, l.Stock, l.AutorId, l.Autor?.Nombre ?? "", l.Estado);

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
        var errors = await _service.ValidateBusinessRulesAsync(input, null);
        if (errors.Count > 0)
        {
            foreach (var (k, v) in errors) ModelState.AddModelError(k, v);
            return ValidationProblem(title: "Uno o más campos no son válidos.", modelStateDictionary: ModelState); // 400 application/problem+json
        }

        var libro = await _service.CreateAsync(input);
        var creado = await _service.GetAsync(libro.Id);
        return CreatedAtRoute("GetLibro", new { id = libro.Id }, ToDto(creado!));
    }

    // PUT
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, LibroInput input)
    {
        if (!EsAdmin)
        {
            input.Estado = null;
            var actual = await _service.GetAsync(id);
            if (actual is null || actual.Estado != EstadoRegistro.Activo) return NotFound();
        }

        var errors = await _service.ValidateBusinessRulesAsync(input, id);
        if (errors.Count > 0)
        {
            foreach (var (k, v) in errors) ModelState.AddModelError(k, v);
            return ValidationProblem(title: "Uno o más campos no son válidos.", modelStateDictionary: ModelState);
        }

        return await _service.UpdateAsync(id, input) ? NoContent() : NotFound();
    }

    // DELETE
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id) =>
        await _service.DeleteAsync(id) ? NoContent() : NotFound();
}