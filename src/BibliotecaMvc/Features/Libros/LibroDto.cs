namespace BibliotecaMvc.Features.Libros;

public record LibroDto(
    int Id, 
    string Titulo, 
    string Isbn, 
    int AnioPublicacion, 
    decimal Precio, 
    int Stock, 
    int StockMinimo, 
    int AutorId, 
    string Autor, 
    EstadoRegistro Estado);
