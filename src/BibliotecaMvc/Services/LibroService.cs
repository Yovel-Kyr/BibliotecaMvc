using BibliotecaMvc.Data;
using BibliotecaMvc.Models;
using BibliotecaMvc.ViewModels;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaMvc.Services;

public class LibroService : ILibroService
{
    private readonly ApplicationDbContext _db;
    public LibroService(ApplicationDbContext db) => _db = db;

    public async Task<PaginatedList<Libro>> ListAsync(LibroQuery q)
    {
        IQueryable<Libro> query = _db.Libros.AsNoTracking().Include(l => l.Autor);

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = q.Search.Trim().ToLower();
            query = query.Where(l => l.Titulo.ToLower().Contains(term)
                                  || l.Isbn.Contains(term)
                                  || l.Autor.Nombre.ToLower().Contains(term));
        }

        if (q.AutorId.HasValue)
            query = query.Where(l => l.AutorId == q.AutorId.Value);

        query = q.Sort switch
        {
            "titulo_desc" => query.OrderByDescending(l => l.Titulo),
            "precio" => query.OrderBy(l => l.Precio),
            "precio_desc" => query.OrderByDescending(l => l.Precio),
            "anio" => query.OrderBy(l => l.AnioPublicacion),
            "anio_desc" => query.OrderByDescending(l => l.AnioPublicacion),
            _ => query.OrderBy(l => l.Titulo)
        };

        return await PaginatedList<Libro>.CreateAsync(query, q.Page, q.PageSize);
    }

    public Task<Libro?> GetAsync(int id) =>
        _db.Libros.AsNoTracking().Include(l => l.Autor).FirstOrDefaultAsync(l => l.Id == id);

    public async Task<Libro> CreateAsync(LibroInput input)
    {
        var libro = new Libro();
        Map(input, libro);
        _db.Libros.Add(libro);
        await _db.SaveChangesAsync();
        return libro;
    }

    public async Task<bool> UpdateAsync(int id, LibroInput input)
    {
        var libro = await _db.Libros.FirstOrDefaultAsync(l => l.Id == id);
        if (libro is null) return false;
        Map(input, libro);
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var libro = await _db.Libros.FirstOrDefaultAsync(l => l.Id == id);
        if (libro is null) return false;
        _db.Libros.Remove(libro);
        await _db.SaveChangesAsync();
        return true;
    }

    public Task<List<Libro>> ListDeletedAsync() =>
        _db.Libros.IgnoreQueryFilters().AsNoTracking()
            .Include(l => l.Autor)               
            .Where(l => l.Eliminado)
            .OrderByDescending(l => l.EliminadoEn)
            .ToListAsync();

    public async Task<RestoreResult> RestoreAsync(int id)
    {
        var libro = await _db.Libros.IgnoreQueryFilters().Include(l => l.Autor)
            .FirstOrDefaultAsync(l => l.Id == id && l.Eliminado);
        if (libro is null) return RestoreResult.NoEncontrado;

        if (libro.Autor.Eliminado) return RestoreResult.AutorEliminado;

        if (await _db.Libros.AnyAsync(l => l.Isbn == libro.Isbn)) return RestoreResult.IsbnDuplicado;

        libro.Eliminado = false;
        libro.EliminadoEn = null;
        await _db.SaveChangesAsync();
        return RestoreResult.Ok;
    }

    public async Task<Dictionary<string, string>> ValidateBusinessRulesAsync(LibroInput input, int? excludeId)
    {
        var errors = new Dictionary<string, string>();

        if (await _db.Libros.AnyAsync(l => l.Isbn == input.Isbn && l.Id != excludeId))
            errors[nameof(LibroInput.Isbn)] = "Ya existe un libro con ese ISBN.";

        if (input.AutorId is null || !await _db.Autores.AnyAsync(a => a.Id == input.AutorId))
            errors[nameof(LibroInput.AutorId)] = "El autor seleccionado no existe.";

        return errors;
    }

    public async Task<SelectList> AutoresSelectListAsync(int? selectedId = null)
    {
        var autores = await _db.Autores.AsNoTracking().OrderBy(a => a.Nombre).ToListAsync();
        return new SelectList(autores, nameof(Autor.Id), nameof(Autor.Nombre), selectedId);
    }

    private static void Map(LibroInput input, Libro libro)
    {
        libro.Titulo = input.Titulo.Trim();
        libro.Isbn = input.Isbn;
        libro.AnioPublicacion = input.AnioPublicacion!.Value;
        libro.Precio = input.Precio!.Value;
        libro.Stock = input.Stock!.Value;
        libro.AutorId = input.AutorId!.Value;
    }
}
