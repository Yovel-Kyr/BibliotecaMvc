namespace BibliotecaMvc.Disponibilidad;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class ModuloDisponibilidadAttribute : Attribute
{
    public ModuloDisponibilidadAttribute(string clave) => Clave = clave.ToLowerInvariant();

    public string Clave { get; }
    public string? Nombre { get; init; }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class SinRestriccionHorariaAttribute : Attribute { }
