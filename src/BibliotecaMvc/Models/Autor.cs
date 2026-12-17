using System.ComponentModel.DataAnnotations;
using BibliotecaMvc.Validation;

namespace BibliotecaMvc.Models;

public class Autor : ISoftDelete
{
    public int Id { get; set; }

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "El nombre debe tener entre 2 y 100 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "La nacionalidad es obligatoria.")]
    [StringLength(60, MinimumLength = 3, ErrorMessage = "La nacionalidad debe tener entre 3 y 60 caracteres.")]
    [RegularExpression(@"^[A-Za-zÁÉÍÓÚÜÑáéíóúüñ][A-Za-zÁÉÍÓÚÜÑáéíóúüñ '\-]*$",
        ErrorMessage = "La nacionalidad solo puede contener letras, espacios, apóstrofes y guiones (sin números).")]
    public string Nacionalidad { get; set; } = string.Empty;

    [Required(ErrorMessage = "La fecha de nacimiento es obligatoria.")]
    [FechaNacimientoValida]
    [DataType(DataType.Date)]
    [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
    [Display(Name = "Fecha de nacimiento")]
    public DateOnly? FechaNacimiento { get; set; }

    public ICollection<Libro> Libros { get; set; } = new List<Libro>();

    [Display(Name = "Estado")]
    public EstadoRegistro Estado { get; set; } = EstadoRegistro.Activo;
    public DateTime? EliminadoEn { get; set; }
}