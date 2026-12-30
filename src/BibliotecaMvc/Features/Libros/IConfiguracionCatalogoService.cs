namespace BibliotecaMvc.Features.Libros;

public record DatosCatalogo(decimal PrecioMaximoLibro, DateTime? ActualizadoEnUtc);

public interface IConfiguracionCatalogoService
{
    Task<DatosCatalogo> ObtenerAsync(CancellationToken ct = default);
    Task<decimal> ObtenerPrecioMaximoAsync(CancellationToken ct = default);
    Task ActualizarPrecioMaximoAsync(decimal precioMaximo, CancellationToken ct = default);
}