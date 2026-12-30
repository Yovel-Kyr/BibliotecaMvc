using Microsoft.AspNetCore.Mvc.Rendering;

namespace BibliotecaMvc.Features.Libros;

public class LibroIndexViewModel
{
    public required PaginatedList<Libro> Resultado { get; init; }
    public string? Q { get; init; }
    public int? AutorId { get; init; }
    public string? Orden { get; init; }
    public required SelectList Autores { get; init; }
}
