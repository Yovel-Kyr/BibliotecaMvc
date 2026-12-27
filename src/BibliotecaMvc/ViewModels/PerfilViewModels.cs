using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using BibliotecaMvc.Models;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace BibliotecaMvc.ViewModels;

public sealed record PerfilDto(
    string Id,
    string Email,
    string? NombreCompleto,
    string? Telefono,
    string? AcercaDe,
    DateTime? FechaRegistroUtc,
    string? AvatarPreset,
    bool TieneFoto)
{
    public static readonly Expression<Func<ApplicationUser, PerfilDto>> Proyeccion = u => new PerfilDto(
        u.Id,
        u.Email ?? "",
        u.NombreCompleto,
        u.PhoneNumber,
        u.AcercaDe,
        u.FechaRegistroUtc,
        u.AvatarPreset,
        u.AvatarMimeType != null);

    public string NombreVisible => string.IsNullOrWhiteSpace(NombreCompleto) ? Email : NombreCompleto;

    public string Inicial => NombreVisible.Length > 0 ? NombreVisible[..1].ToUpperInvariant() : "?";
}

public class EditarPerfilViewModel
{
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(ApplicationUser.NombreMaximo, MinimumLength = 2, ErrorMessage = "El nombre debe tener entre 2 y 100 caracteres.")]
    [Display(Name = "Nombre completo")]
    public string? NombreCompleto { get; set; }

    [RegularExpression(@"^\+?[0-9 ()\-]{7,20}$", ErrorMessage = "El teléfono debe tener de 7 a 20 caracteres: números, espacios, guiones, paréntesis y un + inicial opcional.")]
    [Display(Name = "Teléfono")]
    public string? Telefono { get; set; }

    [StringLength(ApplicationUser.AcercaDeMaximo, ErrorMessage = "«Acerca de» no puede superar los 500 caracteres.")]
    [Display(Name = "Acerca de")]
    public string? AcercaDe { get; set; }

    public string? Preset { get; set; }

    public IFormFile? Archivo { get; set; }

    [BindNever, ValidateNever]
    public PerfilDto? Actual { get; set; }
}