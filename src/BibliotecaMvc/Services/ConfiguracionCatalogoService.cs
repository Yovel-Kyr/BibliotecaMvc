using BibliotecaMvc.Data;
using BibliotecaMvc.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace BibliotecaMvc.Services;

public class ConfiguracionCatalogoService : IConfiguracionCatalogoService
{
    private const string CacheKey = "catalogo:configuracion";
    private static readonly TimeSpan DuracionCache = TimeSpan.FromMinutes(5);

    private readonly ApplicationDbContext _db;
    private readonly IMemoryCache _cache;

    public ConfiguracionCatalogoService(ApplicationDbContext db, IMemoryCache cache) =>
        (_db, _cache) = (db, cache);

    public async Task<DatosCatalogo> ObtenerAsync(CancellationToken ct = default)
    {
        if (_cache.TryGetValue(CacheKey, out DatosCatalogo? enCache) && enCache is not null)
            return enCache;

        var datos = await _db.ConfiguracionesCatalogo.AsNoTracking()
            .Where(c => c.Id == ConfiguracionCatalogo.IdUnico)
            .Select(c => new DatosCatalogo(c.PrecioMaximoLibro, c.ActualizadoEnUtc))
            .FirstOrDefaultAsync(ct)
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

        var config = await _db.ConfiguracionesCatalogo
            .FirstOrDefaultAsync(c => c.Id == ConfiguracionCatalogo.IdUnico, ct);
        if (config is null)
            _db.ConfiguracionesCatalogo.Add(config = new ConfiguracionCatalogo());

        config.PrecioMaximoLibro = precioMaximo;
        config.ActualizadoEnUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        _cache.Set(CacheKey, new DatosCatalogo(config.PrecioMaximoLibro, config.ActualizadoEnUtc), DuracionCache);
    }
}