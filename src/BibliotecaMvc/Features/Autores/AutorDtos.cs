using System.ComponentModel.DataAnnotations;

namespace BibliotecaMvc.Features.Autores;

public record AutorDto(
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "El nombre debe tener entre 2 y 100 caracteres.")]
    string Nombre,
    [Required(ErrorMessage = "La nacionalidad es obligatoria.")]
    [StringLength(60, ErrorMessage = "La nacionalidad no puede superar los 60 caracteres.")]
    string? Nacionalidad,
    [Required(ErrorMessage = "La fecha de nacimiento es obligatoria.")]
    DateOnly FechaNacimiento,
    EstadoRegistro? Estado = null);

public record AutorResumenDto(int Id, string Nombre, string Nacionalidad, DateOnly? FechaNacimiento,
    EstadoRegistro Estado, int CantidadLibros);
