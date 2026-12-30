using System.ComponentModel.DataAnnotations;
using BibliotecaMvc.Domain;
using BibliotecaMvc.Features.Libros;
using Xunit;

namespace BibliotecaMvc.Tests;

public class ValidacionStockTests
{
    private static bool EsValido(int? stock)
    {
        var input = new LibroInput { Stock = stock, StockMinimo = 10 };
        var contexto = new ValidationContext(input) { MemberName = nameof(LibroInput.Stock) };
        return Validator.TryValidateProperty(stock, contexto, new List<ValidationResult>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void RechazaVacioYNegativo(int? stock)
    {
        Assert.False(EsValido(stock));
        Assert.NotNull(ReglaStock.Validar(stock));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(200000)]
    [InlineData(int.MaxValue)]
    public void AceptaCeroYPositivosAunqueSuperenElMinimo(int stock)
    {
        Assert.True(EsValido(stock));
        Assert.Null(ReglaStock.Validar(stock));
    }
}