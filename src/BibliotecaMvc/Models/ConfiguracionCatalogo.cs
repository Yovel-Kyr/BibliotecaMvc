namespace BibliotecaMvc.Models;

public class ConfiguracionCatalogo
{
    public const int IdUnico = 1;
    public const decimal PrecioMaximoPorDefecto = 10.00m;
    public const int PrecioTopeAbsoluto = 100000;

    public int Id { get; set; } = IdUnico;
    public decimal PrecioMaximoLibro { get; set; } = PrecioMaximoPorDefecto;
    public DateTime ActualizadoEnUtc { get; set; } = DateTime.UtcNow;
}