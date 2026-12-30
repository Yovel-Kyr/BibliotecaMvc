using System.ComponentModel.DataAnnotations;

namespace BibliotecaMvc.Features.Disponibilidad;

public class DisponibilidadInput
{
    private const string Formato = @"^([01]\d|2[0-3]):[0-5]\d$";

    [Required(ErrorMessage = "La hora de inicio es obligatoria.")]
    [RegularExpression(Formato, ErrorMessage = "La hora de inicio debe tener el formato HH:mm.")]
    public string HoraInicio { get; set; } = string.Empty;

    [Required(ErrorMessage = "La hora de fin es obligatoria.")]
    [RegularExpression(Formato, ErrorMessage = "La hora de fin debe tener el formato HH:mm.")]
    public string HoraFin { get; set; } = string.Empty;

    [Required(ErrorMessage = "Indica si la restricción está activa.")]
    public bool? RestriccionActiva { get; set; }
}

public class ZonaHorariaInput
{
    [Required(ErrorMessage = "Elige una zona horaria.")]
    public string ZonaHoraria { get; set; } = string.Empty;
}

public record DisponibilidadDto(
    int Id, string Clave, string Nombre, IReadOnlyList<string> Rutas, string HoraInicio, string HoraFin,
    bool RestriccionActiva, bool Disponible, string HoraActual, string ZonaHoraria, DateTime? ActualizadoEn);
