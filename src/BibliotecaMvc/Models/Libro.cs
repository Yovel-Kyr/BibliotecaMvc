namespace BibliotecaMvc.Models;

public class Libro : ISoftDelete
{
    public int Id { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string Isbn { get; set; } = string.Empty;
    public int AnioPublicacion { get; set; }
    public decimal Precio { get; set; }
    public int Stock { get; set; }
    public int StockMinimo { get; set; } = 10;

    public int AutorId { get; set; }
    public Autor Autor { get; set; } = null!;

    public EstadoRegistro Estado { get; set; } = EstadoRegistro.Activo;
    public DateTime? EliminadoEn { get; set; }
}