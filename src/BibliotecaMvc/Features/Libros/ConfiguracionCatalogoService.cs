using Microsoft.Extensions.Caching.Memory;

namespace BibliotecaMvc.Features.Libros;

public class ConfiguracionCatalogoService : IConfiguracionCatalogoService
{
    private const string CacheKey = "catalogo:configuracion";
    private static readonly TimeSpan DuracionCache = TimeSpan.FromMinutes(5);

    private readonly SqlDb _db;
    private readonly IMemoryCache _cache;

    public ConfiguracionCatalogoService(SqlDb db, IMemoryCache cache) =>
        (_db, _cache) = (db, cache);

    public async Task<DatosCatalogo> ObtenerAsync(CancellationToken ct = default)
    {
        if (_cache.TryGetValue(CacheKey, out DatosCatalogo? enCache) && enCache is not null)
            return enCache;

        var datos = (await _db.ConsultarAsync(
                "SELECT PrecioMaximoLibro, ActualizadoEnUtc FROM dbo.ConfiguracionesCatalogo WHERE Id = @id",
                r => new DatosCatalogo(r.GetDecimal(0), r.GetDateTime(1)), ct,
                P.Int("@id", ConfiguracionCatalogo.IdUnico)))
            .FirstOrDefault()
            ?? new DatosCatalogo(ConfiguracionCatalogo.PrecioMaximoPorDefecto, null);

        _cache.Set(CacheKey, datos, DuracionCache);
        return datos;
    }

    public async Task<decimal> ObtenerPrecioMaximoAsync(CancellationToken ct = default) =>
        (await ObtenerAsync(ct)).PrecioMaximoLibro;

    public async Task ActualizarPrecioMaximoAsync(decimal precioMaximo, CancellationToken ct = default)
    {
        if (precioMaximo <= 0 || precioMaximo > ConfiguracionCatalogo.PrecioTopeAbsoluto)
            throw new ArgumentOutOfRangeException(nameof(precioMaximo),
                $"El precio máximo debe ser mayor a 0 y no superar {ConfiguracionCatalogo.PrecioTopeAbsoluto}.");

        if (decimal.Round(precioMaximo, 2) != precioMaximo)
            throw new ArgumentOutOfRangeException(nameof(precioMaximo), "Use como máximo 2 decimales.");

        var ahora = DateTime.UtcNow;
        await _db.EjecutarAsync("""
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            UPDATE dbo.ConfiguracionesCatalogo WITH (UPDLOCK, SERIALIZABLE)
            SET PrecioMaximoLibro = @precio, ActualizadoEnUtc = @ahora
            WHERE Id = @id;
            IF @@ROWCOUNT = 0
                INSERT INTO dbo.ConfiguracionesCatalogo (Id, PrecioMaximoLibro, ActualizadoEnUtc)
                VALUES (@id, @precio, @ahora);
            COMMIT TRANSACTION;
            """, ct,
            P.Int("@id", ConfiguracionCatalogo.IdUnico), P.Decimal("@precio", precioMaximo),
            P.FechaHora("@ahora", ahora));

        _cache.Set(CacheKey, new DatosCatalogo(precioMaximo, ahora), DuracionCache);
    }
}
