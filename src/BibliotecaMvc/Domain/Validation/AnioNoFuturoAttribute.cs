using System.ComponentModel.DataAnnotations;

namespace BibliotecaMvc.Domain.Validation;

/// <summary>AnioPublicacion &lt;= año actual (MVC y API).</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class AnioNoFuturoAttribute : ValidationAttribute
{
    public AnioNoFuturoAttribute() : base("El año de publicación no puede ser mayor al año actual.") { }

    public override bool IsValid(object? value) => value is not int anio || anio <= DateTime.Today.Year;
}
