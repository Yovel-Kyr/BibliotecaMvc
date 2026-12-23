using System.ComponentModel.DataAnnotations;
using BibliotecaMvc.Models;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace BibliotecaMvc.ViewModels;

public class LibroInput
{
    [Required(ErrorMessage = "El título es obligatorio.")]
    [StringLength(150, MinimumLength = 2, ErrorMessage = "El título debe tener entre 2 y 150 caracteres.")]
    [Display(Name = "Título")]
    public string Titulo { get; set; } = string.Empty;

    [Required(ErrorMessage = "El ISBN es obligatorio.")]
    [RegularExpression(@"^\d{13}$", ErrorMessage = "El ISBN debe tener exactamente 13 dígitos numéricos.")]
    public string Isbn { get; set; } = string.Empty;

    [Required(ErrorMessage = "El año de publicación es obligatorio.")]
    [Range(1400, 2100, ErrorMessage = "El año debe estar entre 1400 y 2100.")]
    [Display(Name = "Año de publicación")]
    public int? AnioPublicacion { get; set; } = DateTime.Today.Year;

    [Required(ErrorMessage = "El precio es obligatorio.")]
    [Range(0.01, ConfiguracionCatalogo.PrecioTopeAbsoluto, ErrorMessage = "El precio debe estar entre 0.01 y 100000.")]
    [DataType(DataType.Currency)]
    public decimal? Precio { get; set; }

    [Required(ErrorMessage = "El stock es obligatorio.")]
    [Range(0, 100000, ErrorMessage = "El stock debe estar entre 0 y 100000.")]
    public int? Stock { get; set; }

    [Range(0, 100000, ErrorMessage = "El stock mínimo debe estar entre 0 y 100000.")]
    [Display(Name = "Stock mínimo")]
    public int? StockMinimo { get; set; }

    [Required(ErrorMessage = "Seleccione un autor.")]
    [Display(Name = "Autor")]
    public int? AutorId { get; set; }

    [Display(Name = "Estado")]
    public EstadoRegistro? Estado { get; set; }
}

public class LibroFormViewModel : LibroInput
{
    public int Id { get; set; }

    [BindNever, ValidateNever]
    public SelectList? Autores { get; set; }

    // Solo lo aplica un Admin; en el resto de usuarios se ignora.
    [Range(0.01, ConfiguracionCatalogo.PrecioTopeAbsoluto,
        ErrorMessage = "El precio máximo debe estar entre 0.01 y 100000.")]
    [Display(Name = "Precio máximo")]
    public decimal? PrecioMaximo { get; set; }

    // Valor guardado en BD: nunca se toma del formulario.
    [BindNever, ValidateNever]
    public decimal PrecioMaximoVigente { get; set; }
}