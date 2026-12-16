namespace BibliotecaMvc.Models;

public class AjusteDisponibilidad
{
    public int Id { get; set; }
    public string ZonaHoraria { get; set; } = string.Empty;
    public DateTime? ActualizadoEn { get; set; }
    public string? ActualizadoPor { get; set; }
}

public class DisponibilidadApi
{
    public int Id { get; set; }

    public string Clave { get; set; } = string.Empty;

    public string Nombre { get; set; } = string.Empty;

    public TimeOnly HoraInicio { get; set; }

    public TimeOnly HoraFin { get; set; }

    public bool RestriccionActiva { get; set; }

    public DateTime? ActualizadoEn { get; set; }
    public string? ActualizadoPor { get; set; }
}
