using System.ComponentModel.DataAnnotations;
using BibliotecaMvc.Data;
using BibliotecaMvc.Disponibilidad;
using BibliotecaMvc.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaMvc.Controllers;

[Authorize(Roles = "User,Admin")]
[ApiController]
[Route("api/autores")]
[ModuloDisponibilidad("autores", Nombre = "Autores")]
public class AutoresApiController : ControllerBase
{
    private static readonly DateOnly FechaMinimaNacimiento = new(1000, 1, 1);

    private readonly ApplicationDbContext _db;

    public AutoresApiController(ApplicationDbContext db) => _db = db;

    private bool EsAdmin => User.IsInRole("Admin");

    public record AutorDto(
        [Required(ErrorMessage = "El nombre es obligatorio.")]
        [StringLength(120, MinimumLength = 2, ErrorMessage = "El nombre debe tener entre 2 y 120 caracteres.")]
        string Nombre,
        [Required(ErrorMessage = "La nacionalidad es obligatoria.")]
        [StringLength(80, ErrorMessage = "La nacionalidad no puede superar los 80 caracteres.")]
        string? Nacionalidad,
        [Required(ErrorMessage = "La fecha de nacimiento es obligatoria.")]
        DateOnly FechaNacimiento,
        EstadoRegistro? Estado = null
    );

    [Authorize(Roles = "User,Admin")]
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var query = _db.Autores.AsNoTracking().AsQueryable();
        if (!EsAdmin)
            query = query.Where(a => a.Estado == EstadoRegistro.Activo);

        var autores = await query
            .OrderBy(a => a.Nombre)
            .Select(a => new
            {
                a.Id,
                a.Nombre,
                a.Nacionalidad,
                a.FechaNacimiento,
                a.Estado,
                CantidadLibros = a.Libros.Count(l => EsAdmin || l.Estado == EstadoRegistro.Activo)
            })
            .ToListAsync(ct);

        return Ok(autores);
    }

    [Authorize(Roles = "User,Admin")]
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        if (id <= 0) return BadRequest(new { message = "El id debe ser mayor que cero." });

        var query = _db.Autores.AsNoTracking().Where(a => a.Id == id);
        if (!EsAdmin)
            query = query.Where(a => a.Estado == EstadoRegistro.Activo);

        var autor = await query
            .Select(a => new
            {
                a.Id,
                a.Nombre,
                a.Nacionalidad,
                a.FechaNacimiento,
                a.Estado,
                CantidadLibros = a.Libros.Count(l => EsAdmin || l.Estado == EstadoRegistro.Activo)
            })
            .FirstOrDefaultAsync(ct);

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
            FechaNacimiento = dto.FechaNacimiento,
            Estado = EstadoRegistro.Activo
        };

        _db.Autores.Add(autor);
        await _db.SaveChangesAsync(ct);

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

        var existente = await _db.Autores.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (existente is null) return NotFound();

        existente.Nombre = dto.Nombre.Trim();
        existente.Nacionalidad = dto.Nacionalidad!.Trim();
        existente.FechaNacimiento = dto.FechaNacimiento;
        if (dto.Estado is { } nuevo) existente.Estado = nuevo;

        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        if (id <= 0) return BadRequest(new { message = "El id debe ser mayor que cero." });

        var autor = await _db.Autores.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (autor is null) return NotFound();

        if (autor.Estado == EstadoRegistro.Activo)
        {
            autor.Estado = EstadoRegistro.Inactivo;
        }
        else
        {
            if (await _db.Libros.AnyAsync(l => l.AutorId == id, ct))
                return Conflict(new { message = "No se puede eliminar un autor que tiene libros asociados." });

            _db.Autores.Remove(autor);
        }

        await _db.SaveChangesAsync(ct);
        return NoContent();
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