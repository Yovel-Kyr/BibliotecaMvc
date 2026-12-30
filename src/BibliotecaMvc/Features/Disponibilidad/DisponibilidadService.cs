using System.Globalization;
using Microsoft.Extensions.Caching.Memory;

namespace BibliotecaMvc.Features.Disponibilidad;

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

    private readonly SqlDb _db;
    private readonly IMemoryCache _cache;
    private readonly TimeProvider _reloj;
    private readonly TimeZoneInfo _zonaInicial;

    private readonly SemaphoreSlim _candado = new(1, 1);

    public DisponibilidadService(SqlDb db, IMemoryCache cache, TimeProvider reloj, TimeZoneInfo zona)
        => (_db, _cache, _reloj, _zonaInicial) = (db, cache, reloj, zona);

    private record Instantanea(TimeZoneInfo Zona, IReadOnlyDictionary<string, ConfiguracionModulo> Modulos);

    public async Task<string> ObtenerZonaAsync(CancellationToken ct = default) =>
        (await ObtenerAsync(ct)).Zona.Id;

    public async Task<bool> ActualizarZonaAsync(string zona, string? usuario, CancellationToken ct = default)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(zona, out _)) return false;

        await _candado.WaitAsync(ct);
        try
        {
            try
            {
                await _db.EjecutarAsync("""
                    SET XACT_ABORT ON;
                    BEGIN TRANSACTION;
                    UPDATE dbo.AjustesDisponibilidad WITH (UPDLOCK, SERIALIZABLE)
                    SET ZonaHoraria = @zona, ActualizadoEn = @ahora, ActualizadoPor = @usuario
                    WHERE Id = 1;
                    IF @@ROWCOUNT = 0
                        INSERT INTO dbo.AjustesDisponibilidad (Id, ZonaHoraria, ActualizadoEn, ActualizadoPor)
                        VALUES (1, @zona, @ahora, @usuario);
                    COMMIT TRANSACTION;
                    """, ct,
                    P.Texto("@zona", zona), P.FechaHora("@ahora", _reloj.GetUtcNow().UtcDateTime),
                    P.Texto("@usuario", usuario));
            }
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
            var ahora = _reloj.GetUtcNow().UtcDateTime;
            try
            {
                var filas = await _db.EjecutarAsync("""
                    UPDATE dbo.DisponibilidadApis
                    SET HoraInicio = @inicio, HoraFin = @fin, RestriccionActiva = @activa,
                        ActualizadoEn = @ahora, ActualizadoPor = @usuario
                    WHERE Id = @id
                    """, ct,
                    P.Int("@id", id), P.Hora("@inicio", inicio), P.Hora("@fin", fin), P.Bit("@activa", activa),
                    P.FechaHora("@ahora", ahora), P.Texto("@usuario", usuario));
                if (filas == 0) return null;
            }
            finally { _cache.Remove(CacheKey); }

            var fila = (await ConsultarModulosAsync(id, ct)).FirstOrDefault();
            return fila is null ? null : Estado(fila, zona);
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

            var modulos = (await ConsultarModulosAsync(null, ct)).ToDictionary(d => d.Clave);

            var guardada = await _db.EscalarAsync<string>(
                "SELECT ZonaHoraria FROM dbo.AjustesDisponibilidad WHERE Id = 1", ct);
            var zona = guardada is not null && TimeZoneInfo.TryFindSystemTimeZoneById(guardada, out var z)
                ? z : _zonaInicial;
            datos = new(zona, modulos);

            _cache.Set(CacheKey, datos, Caducidad);
            return datos;
        }
        finally { _candado.Release(); }
    }

    private Task<List<ConfiguracionModulo>> ConsultarModulosAsync(int? id, CancellationToken ct) =>
        _db.ConsultarAsync("""
            SELECT Id, Clave, Nombre, HoraInicio, HoraFin, RestriccionActiva, ActualizadoEn
            FROM dbo.DisponibilidadApis
            WHERE @id IS NULL OR Id = @id
            """, r => new ConfiguracionModulo(r.GetInt32(0), r.GetString(1), r.GetString(2),
                TimeOnly.FromTimeSpan(r.GetTimeSpan(3)), TimeOnly.FromTimeSpan(r.GetTimeSpan(4)),
                r.GetBoolean(5), r.FechaHoraONull(6)),
            ct, P.Int("@id", id));
}
