namespace BibliotecaMvc.Features.Libros;

public static class InventarioConfiguracion
{
    public static int StockMinimoPorDefecto(this IConfiguration config) =>
        Math.Max(0, config.GetValue("Inventario:StockMinimoPorDefecto", 10));
}