namespace BibliotecaMvc.Models;

public class PoliticaInventario
{
    public int Id { get; set; } // 1 (singleton)
    public int StockMinimo { get; set; } = 10;
    public DateTime ActualizadoEn { get; set; } = DateTime.UtcNow;
    public string? ActualizadoPor { get; set; }
}