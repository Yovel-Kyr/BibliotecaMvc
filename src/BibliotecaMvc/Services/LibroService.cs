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

        if (q.SoloActivos)
            query = query.Where(l => l.Estado == EstadoRegistro.Activo);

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
        var libro = new Libro { Estado = EstadoRegistro.Activo };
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
        if (input.Estado is { } estado && estado.EsEditable()) libro.Estado = estado;
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ActivarAsync(int id)
    {
        var libro = await _db.Libros.FirstOrDefaultAsync(l => l.Id == id);
        if (libro is null || libro.Estado != EstadoRegistro.Inactivo) return false;
        libro.Estado = EstadoRegistro.Activo;
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(int id) =>
        (await DeleteManyAsync(new[] { id })).NoEncontrados == 0;

    public async Task<ResumenEliminacion> DeleteManyAsync(IEnumerable<int> ids)
    {
        var pedidos = ids.Distinct().ToList();
        var libros = await _db.Libros.Where(l => pedidos.Contains(l.Id)).ToListAsync();

        int inactivados = 0, eliminados = 0;
        foreach (var libro in libros)
        {
            if (libro.Estado == EstadoRegistro.Activo)
            {
                libro.Estado = EstadoRegistro.Inactivo;
                inactivados++;
            }
            else
            {
                _db.Libros.Remove(libro);
                eliminados++;
            }
        }

        await _db.SaveChangesAsync();
        return new ResumenEliminacion(inactivados, eliminados, pedidos.Count - libros.Count);
    }

    public Task<List<Libro>> ListDeletedAsync() =>
        _db.Libros.IgnoreQueryFilters().AsNoTracking()
            .Include(l => l.Autor)
            .Where(l => l.Estado == EstadoRegistro.Eliminado)
            .OrderByDescending(l => l.EliminadoEn)
            .ToListAsync();

    public async Task<RestoreResult> RestoreAsync(int id)
    {
        var libro = await _db.Libros.IgnoreQueryFilters().Include(l => l.Autor)
            .FirstOrDefaultAsync(l => l.Id == id && l.Estado == EstadoRegistro.Eliminado);
        if (libro is null) return RestoreResult.NoEncontrado;

        if (libro.Autor.Estado == EstadoRegistro.Eliminado) return RestoreResult.AutorEliminado;
        if (libro.Autor.Estado != EstadoRegistro.Activo) return RestoreResult.AutorInactivo;

        if (await _db.Libros.AnyAsync(l => l.Isbn == libro.Isbn)) return RestoreResult.IsbnDuplicado;

        libro.Estado = EstadoRegistro.Activo;
        libro.EliminadoEn = null;
        await _db.SaveChangesAsync();
        return RestoreResult.Ok;
    }

    public async Task<Dictionary<string, string>> ValidateBusinessRulesAsync(LibroInput input, int? excludeId)
    {
        var errors = new Dictionary<string, string>();

        if (await _db.Libros.AnyAsync(l => l.Isbn == input.Isbn && l.Id != excludeId))
            errors[nameof(LibroInput.Isbn)] = "Ya existe un libro con ese ISBN.";

        if (input.Estado is { } estado && !estado.EsEditable())
            errors[nameof(LibroInput.Estado)] = "El estado solo puede ser Activo o Inactivo.";

        if (input.AutorId is null)
        {
            errors[nameof(LibroInput.AutorId)] = "El autor seleccionado no existe.";
        }
        else
        {
            var estadoAutor = await _db.Autores.AsNoTracking()
                .Where(a => a.Id == input.AutorId)
                .Select(a => (EstadoRegistro?)a.Estado)
                .FirstOrDefaultAsync();

            if (estadoAutor is null)
            {
                errors[nameof(LibroInput.AutorId)] = "El autor seleccionado no existe.";
            }
            else if (estadoAutor != EstadoRegistro.Activo)
            {
                var conservaAutor = excludeId.HasValue &&
                    await _db.Libros.AnyAsync(l => l.Id == excludeId && l.AutorId == input.AutorId);
                if (!conservaAutor)
                    errors[nameof(LibroInput.AutorId)] = "Solo se pueden asociar libros a autores activos.";
            }
        }

        return errors;
    }

    public async Task<SelectList> AutoresSelectListAsync(int? selectedId = null, bool soloActivos = true)
    {
        var autores = await _db.Autores.AsNoTracking()
            .Where(a => !soloActivos || a.Estado == EstadoRegistro.Activo || a.Id == selectedId)
            .OrderBy(a => a.Nombre)
            .Select(a => new
            {
                a.Id,
                Nombre = a.Estado == EstadoRegistro.Activo ? a.Nombre : a.Nombre + " (inactivo)"
            })
            .ToListAsync();
        return new SelectList(autores, "Id", "Nombre", selectedId);
    }

    private static void Map(LibroInput input, Libro libro)
    {
        libro.Titulo = input.Titulo.Trim();
        libro.Isbn = input.Isbn;
        libro.AnioPublicacion = input.AnioPublicacion!.Value;
        libro.Precio = input.Precio!.Value;
        libro.Stock = input.Stock!.Value;
        libro.StockMinimo = input.StockMinimo ?? libro.StockMinimo;
        libro.AutorId = input.AutorId!.Value;
    }
}