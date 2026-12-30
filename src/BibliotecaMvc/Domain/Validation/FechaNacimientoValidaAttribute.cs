using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace BibliotecaMvc.Domain.Validation;

[AttributeUsage(AttributeTargets.Property)]
public class FechaNacimientoValidaAttribute : ValidationAttribute, IClientModelValidator
{
    public const int AnioMinimo = 1000;

    public FechaNacimientoValidaAttribute()
        => ErrorMessage = "La fecha de nacimiento no puede ser futura ni anterior al año 1000.";

    public override bool IsValid(object? value)
    {
        if (value is null) return true;
        if (value is not DateOnly fecha) return false;
        return fecha <= DateOnly.FromDateTime(DateTime.Today) && fecha.Year >= AnioMinimo;
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        context.Attributes.TryAdd("data-val", "true");
        context.Attributes.TryAdd("data-val-fechanacimiento", FormatErrorMessage(context.ModelMetadata.GetDisplayName()));
    }
}
