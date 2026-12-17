using System.Globalization;
using BibliotecaMvc.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace BibliotecaMvc.Disponibilidad;

public record ConfiguracionModulo(
    int Id, string Clave, string Nombre, TimeOnly HoraInicio, TimeOnly HoraFin,
    bool RestriccionActiva, DateTime? ActualizadoEn);

public record EstadoModulo(ConfiguracionModulo Config, TimeOnly HoraActual, bool Disponible, string ZonaHoraria);

public record BloqueoHorario(
    string Clave, string Modulo, string HoraActual, string HoraInicio, string HoraFin, string ZonaHoraria)
{
    public string Mensaje =>
        $"{Modulo} está temporalmente no disponible. Horario de atención: {HoraInicio} a {HoraFin}.";
}

public interface IDisponibilidadService
{
    Task<string> ObtenerZonaAsync(CancellationToken ct = default);
    Task<bool> ActualizarZonaAsync(string zona, string? usuario, CancellationToken ct = default);
    Task<IReadOnlyList<EstadoModulo>> ListarAsync(CancellationToken ct = default);
    Task<EstadoModulo?> EvaluarAsync(string clave, CancellationToken ct = default);

    Task<BloqueoHorario?> ObtenerBloqueoAsync(string clave, CancellationToken ct = default);

    Task<EstadoModulo?> ActualizarAsync(int id, TimeOnly inicio, TimeOnly fin, bool activa,
        string? usuario, CancellationToken ct = default);
}


public class DisponibilidadService : IDisponibilidadService
{
    private const string CacheKey = "disponibilidad:config";
    private static readonly TimeSpan Caducidad = TimeSpan.FromSeconds(30);

    private readonly IServiceScopeFactory _scopes;
    private readonly IMemoryCache _cache;
    private readonly TimeProvider _reloj;
    private readonly TimeZoneInfo _zonaInicial;

    private readonly SemaphoreSlim _candado = new(1, 1);

    public DisponibilidadService(IServiceScopeFactory scopes, IMemoryCache cache,
        TimeProvider reloj, TimeZoneInfo zona)
        => (_scopes, _cache, _reloj, _zonaInicial) = (scopes, cache, reloj, zona);

    private record Instantanea(TimeZoneInfo Zona, IReadOnlyDictionary<string, ConfiguracionModulo> Modulos);

    public async Task<string> ObtenerZonaAsync(CancellationToken ct = default) =>
        (await ObtenerAsync(ct)).Zona.Id;

    public async Task<bool> ActualizarZonaAsync(string zona, string? usuario, CancellationToken ct = default)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(zona, out _)) return false;

        await _candado.WaitAsync(ct);
        try
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var ajuste = await db.AjustesDisponibilidad.FirstOrDefaultAsync(a => a.Id == 1, ct);
            if (ajuste is null) db.AjustesDisponibilidad.Add(ajuste = new() { Id = 1 });

            ajuste.ZonaHoraria = zona;
            ajuste.ActualizadoEn = _reloj.GetUtcNow().UtcDateTime;
            ajuste.ActualizadoPor = usuario;
            try { await db.SaveChangesAsync(ct); }
            finally { _cache.Remove(CacheKey); }
            return true;
        }
        finally { _candado.Release(); }
    }

    public static bool EnVentana(TimeOnly ahora, TimeOnly inicio, TimeOnly fin) => ahora.IsBetween(inicio, fin);

    public async Task<IReadOnlyList<EstadoModulo>> ListarAsync(CancellationToken ct = default)
    {
        var datos = await ObtenerAsync(ct);
        return datos.Modulos.Values.OrderBy(c => c.Nombre).Select(c => Estado(c, datos.Zona)).ToList();
    }

    public async Task<EstadoModulo?> EvaluarAsync(string clave, CancellationToken ct = default)
    {
        var datos = await ObtenerAsync(ct);
        return datos.Modulos.TryGetValue(clave, out var c) ? Estado(c, datos.Zona) : null;
    }

    public async Task<BloqueoHorario?> ObtenerBloqueoAsync(string clave, CancellationToken ct = default)
    {
        var estado = await EvaluarAsync(clave, ct);
        if (estado is null || estado.Disponible) return null;

        return new BloqueoHorario(clave, estado.Config.Nombre, Hora(estado.HoraActual),
            Hora(estado.Config.HoraInicio), Hora(estado.Config.HoraFin), estado.ZonaHoraria);
    }

    public async Task<EstadoModulo?> ActualizarAsync(int id, TimeOnly inicio, TimeOnly fin, bool activa,
        string? usuario, CancellationToken ct = default)
    {
        var zona = (await ObtenerAsync(ct)).Zona;

        await _candado.WaitAsync(ct);
        try
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var fila = await db.DisponibilidadApis.FirstOrDefaultAsync(d => d.Id == id, ct);
            if (fila is null) return null;

            fila.HoraInicio = inicio;
            fila.HoraFin = fin;
            fila.RestriccionActiva = activa;
            fila.ActualizadoEn = _reloj.GetUtcNow().UtcDateTime;
            fila.ActualizadoPor = usuario;
            try { await db.SaveChangesAsync(ct); }
            finally { _cache.Remove(CacheKey); }

            return Estado(new(fila.Id, fila.Clave, fila.Nombre, inicio, fin, activa, fila.ActualizadoEn), zona);
        }
        finally { _candado.Release(); }
    }

    private static string Hora(TimeOnly t) => t.ToString("HH:mm", CultureInfo.InvariantCulture);

    private EstadoModulo Estado(ConfiguracionModulo c, TimeZoneInfo zona)
    {
        var ahora = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(_reloj.GetUtcNow(), zona).DateTime);
        return new(c, ahora, !c.RestriccionActiva || EnVentana(ahora, c.HoraInicio, c.HoraFin), zona.Id);
    }

    private async Task<Instantanea> ObtenerAsync(CancellationToken ct)
    {
        if (_cache.TryGetValue(CacheKey, out Instantanea? datos))
            return datos!;

        await _candado.WaitAsync(ct);
        try
        {
            if (_cache.TryGetValue(CacheKey, out datos)) return datos!;

            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var modulos = await db.DisponibilidadApis.AsNoTracking()
                .Select(d => new ConfiguracionModulo(d.Id, d.Clave, d.Nombre, d.HoraInicio, d.HoraFin,
                    d.RestriccionActiva, d.ActualizadoEn))
                .ToDictionaryAsync(d => d.Clave, ct);

            var guardada = await db.AjustesDisponibilidad.AsNoTracking()
                .Select(a => a.ZonaHoraria).FirstOrDefaultAsync(ct);
            var zona = guardada is not null && TimeZoneInfo.TryFindSystemTimeZoneById(guardada, out var z)
                ? z : _zonaInicial;
            datos = new(zona, modulos);

            _cache.Set(CacheKey, datos, Caducidad);
            return datos;
        }
        finally { _candado.Release(); }
    }
}