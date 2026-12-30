
namespace BibliotecaMvc.Features.Papelera;

public class PapeleraViewModel
{
    public required List<Libro> Libros { get; init; }
    public required List<Autor> Autores { get; init; }
    public string Tab { get; init; } = "libros";
}
