namespace BibliotecaMvc.Features.Perfil;

public sealed record AvatarPresetInfo(string Clave, string Nombre, string? Icono);

public static class AvatarPresets
{
    public const string Inicial = "inicial";

    public static readonly IReadOnlyList<AvatarPresetInfo> Todos = new AvatarPresetInfo[]
    {
        new(Inicial, "Inicial", null),
        new("libro", "Libro", "bi-book-half"),
        new("pluma", "Pluma", "bi-feather"),
        new("estrella", "Estrella", "bi-star-fill"),
        new("cafe", "Café", "bi-cup-hot-fill")
    };

    public static AvatarPresetInfo Obtener(string? clave) =>
        Todos.FirstOrDefault(p => p.Clave == clave) ?? Todos[0];

    public static bool Existe(string? clave) => Todos.Any(p => p.Clave == clave);
}