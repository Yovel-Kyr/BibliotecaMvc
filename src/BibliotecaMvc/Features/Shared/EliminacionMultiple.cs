namespace BibliotecaMvc.Features.Shared;

public class EliminarSeleccionadosInput
{
    public List<int> Ids { get; set; } = new();
}

public record ResumenEliminacion(int Inactivados, int Eliminados, int NoEncontrados = 0, int Omitidos = 0)
{
    public bool HayCambios => Inactivados + Eliminados > 0;

    public string? MensajeExito()
    {
        var partes = new List<string>();
        if (Inactivados > 0) partes.Add($"Pasaron a Inactivo: {Inactivados}");
        if (Eliminados > 0) partes.Add($"Enviados a la Papelera: {Eliminados}");
        return partes.Count == 0 ? null : string.Join(" · ", partes) + ".";
    }
}