using System.ComponentModel.DataAnnotations;
using BibliotecaMvc.Data;
using BibliotecaMvc.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaMvc.Controllers;

[ApiController]
[Route("api/autores")]
[Authorize(Roles = "Admin")]
public class AutoresApiController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public AutoresApiController(ApplicationDbContext db) => _db = db;

    public record AutorDto(
        [Required, MaxLength(120)] string Nombre,
        [MaxLength(80)] string? Nacionalidad,
        DateOnly FechaNacimiento
    );

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var autores = await _db.Autores
            .AsNoTracking()
            .OrderBy(a => a.Nombre)
            .Select(a => new
            {
                a.Id,
                a.Nombre,
                a.Nacionalidad,
                a.FechaNacimiento,
                CantidadLibros = a.Libros.Count
            })
            .ToListAsync();

        return Ok(autores);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var autor = await _db.Autores
            .AsNoTracking()
            .Where(a => a.Id == id)
            .Select(a => new
            {
                a.Id,
                a.Nombre,
                a.Nacionalidad,
                a.FechaNacimiento,
                CantidadLibros = a.Libros.Count
            })
            .FirstOrDefaultAsync();

        return autor is null ? NotFound() : Ok(autor);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] AutorDto dto)
    {
        var autor = new Autor
        {
            Nombre = dto.Nombre,
            Nacionalidad = dto.Nacionalidad,
            FechaNacimiento = dto.FechaNacimiento
        };

        _db.Autores.Add(autor);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = autor.Id }, new
        {
            autor.Id,
            autor.Nombre,
            autor.Nacionalidad,
            autor.FechaNacimiento
        });
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] AutorDto dto)
    {
        var existente = await _db.Autores.FirstOrDefaultAsync(a => a.Id == id);
        if (existente is null) return NotFound();

        existente.Nombre = dto.Nombre;
        existente.Nacionalidad = dto.Nacionalidad;
        existente.FechaNacimiento = dto.FechaNacimiento;
        await _db.SaveChangesAsync();

        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var autor = await _db.Autores.FirstOrDefaultAsync(a => a.Id == id);
        if (autor is null) return NotFound();

        if (await _db.Libros.AnyAsync(l => l.AutorId == id))
            return Conflict(new { message = "No se puede eliminar un autor que tiene libros asociados." });

        _db.Autores.Remove(autor);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}