namespace BibliotecaMvc.Models;

public class Libro : ISoftDelete
{
    public int Id { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string Isbn { get; set; } = string.Empty;
    public int AnioPublicacion { get; set; }
    public decimal Precio { get; set; }
    public int Stock { get; set; }

    public int AutorId { get; set; }
    public Autor Autor { get; set; } = null!;

    // Borrado lógico
    public bool Eliminado { get; set; }
    public DateTime? EliminadoEn { get; set; }
}
