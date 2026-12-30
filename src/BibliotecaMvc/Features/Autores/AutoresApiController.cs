using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaMvc.Features.Autores;

[Authorize(Roles = "User,Admin")]
[ApiController]
[Route("api/autores")]
[ModuloDisponibilidad("autores", Nombre = "Autores")]
public class AutoresApiController : ControllerBase
{
    private static readonly DateOnly FechaMinimaNacimiento = new(1000, 1, 1);

    private readonly IAutorService _autores;

    public AutoresApiController(IAutorService autores) => _autores = autores;

    private bool EsAdmin => User.IsInRole("Admin");

    [Authorize(Roles = "User,Admin")]
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        return Ok(await _autores.ResumenAsync(!EsAdmin, ct: ct));
    }

    [Authorize(Roles = "User,Admin")]
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        if (id <= 0) return BadRequest(new { message = "El id debe ser mayor que cero." });

        var autor = (await _autores.ResumenAsync(!EsAdmin, id, ct)).FirstOrDefault();
        return autor is null ? NotFound() : Ok(autor);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] AutorDto dto, CancellationToken ct)
    {
        if (!ValidarDatosAutor(dto, exigirNacionalidad: true))
            return ValidationProblem(ModelState);

        var autor = new Autor
        {
            Nombre = dto.Nombre.Trim(),
            Nacionalidad = dto.Nacionalidad!.Trim(),
            FechaNacimiento = dto.FechaNacimiento
        };

        await _autores.CrearAsync(autor, ct);

        return CreatedAtAction(nameof(GetById), new { id = autor.Id }, new
        {
            autor.Id,
            autor.Nombre,
            autor.Nacionalidad,
            autor.FechaNacimiento,
            autor.Estado
        });
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] AutorDto dto, CancellationToken ct)
    {
        if (id <= 0)
            ModelState.AddModelError(nameof(id), "El id debe ser mayor que cero.");

        ValidarDatosAutor(dto, exigirNacionalidad: true);

        if (dto.Estado is { } estado && !estado.EsEditable())
            ModelState.AddModelError(nameof(dto.Estado), "El estado solo puede ser Activo o Inactivo.");

        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        return await _autores.ActualizarAsync(id, dto.Nombre.Trim(), dto.Nacionalidad!.Trim(),
            dto.FechaNacimiento, dto.Estado, ct)
            ? NoContent()
            : NotFound();
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        if (id <= 0) return BadRequest(new { message = "El id debe ser mayor que cero." });

        var r = await _autores.EliminarAsync(new[] { id }, ct);
        if (r.NoEncontrados > 0) return NotFound();

        return r.Omitidos > 0
            ? Conflict(new { message = "No se puede eliminar un autor que tiene libros asociados." })
            : NoContent();
    }

    private bool ValidarDatosAutor(AutorDto dto, bool exigirNacionalidad)
    {
        if (string.IsNullOrWhiteSpace(dto.Nombre))
            ModelState.AddModelError(nameof(dto.Nombre), "El nombre no puede estar vacío o contener solo espacios.");

        if (exigirNacionalidad && string.IsNullOrWhiteSpace(dto.Nacionalidad))
            ModelState.AddModelError(nameof(dto.Nacionalidad), "La nacionalidad no puede estar vacía.");

        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        if (dto.FechaNacimiento == default)
            ModelState.AddModelError(nameof(dto.FechaNacimiento), "La fecha de nacimiento no es válida.");
        else if (dto.FechaNacimiento > hoy)
            ModelState.AddModelError(nameof(dto.FechaNacimiento), "La fecha de nacimiento no puede ser mayor a la fecha actual.");
        else if (dto.FechaNacimiento < FechaMinimaNacimiento)
            ModelState.AddModelError(nameof(dto.FechaNacimiento), $"La fecha de nacimiento no puede ser anterior al {FechaMinimaNacimiento:dd/MM/yyyy}.");

        return ModelState.IsValid;
    }
}