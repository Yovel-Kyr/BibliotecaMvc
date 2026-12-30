namespace BibliotecaMvc.Domain;

// Regla única de stock: obligatorio y mayor o igual a 0. El stock mínimo no es un tope.
public static class ReglaStock
{
    public const string Obligatorio = "El stock es obligatorio.";
    public const string Invalido = "El stock debe ser un número entero mayor o igual a 0.";

    public static string? Validar(int? stock) =>
        stock is null ? Obligatorio : stock < 0 ? Invalido : null;
}