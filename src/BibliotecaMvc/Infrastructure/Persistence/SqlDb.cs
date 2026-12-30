using System.Data;
using Microsoft.Data.SqlClient;

namespace BibliotecaMvc.Infrastructure.Persistence;

/// <summary>Acceso ADO.NET mínimo. Todo valor externo viaja como SqlParameter.</summary>
public sealed class SqlDb
{
    private readonly string _cadena;

    public SqlDb(string cadena) => _cadena = cadena;

    public async Task<List<T>> ConsultarAsync<T>(string sql, Func<SqlDataReader, T> mapear,
        CancellationToken ct = default, params SqlParameter[] parametros)
    {
        await using var conexion = new SqlConnection(_cadena);
        await conexion.OpenAsync(ct);
        await using var comando = Comando(conexion, sql, parametros);
        await using var lector = await comando.ExecuteReaderAsync(ct);

        var filas = new List<T>();
        while (await lector.ReadAsync(ct)) filas.Add(mapear(lector));
        // Consume el resto para que los errores posteriores del lote no se pierdan.
        while (await lector.NextResultAsync(ct)) { }
        return filas;
    }

    public async Task<int> EjecutarAsync(string sql, CancellationToken ct = default, params SqlParameter[] parametros)
    {
        await using var conexion = new SqlConnection(_cadena);
        await conexion.OpenAsync(ct);
        await using var comando = Comando(conexion, sql, parametros);
        return await comando.ExecuteNonQueryAsync(ct);
    }

    public async Task<T?> EscalarAsync<T>(string sql, CancellationToken ct = default, params SqlParameter[] parametros)
    {
        await using var conexion = new SqlConnection(_cadena);
        await conexion.OpenAsync(ct);
        await using var comando = Comando(conexion, sql, parametros);
        var valor = await comando.ExecuteScalarAsync(ct);
        return valor is null or DBNull ? default : (T)valor;
    }

    private static SqlCommand Comando(SqlConnection conexion, string sql, SqlParameter[] parametros)
    {
        var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddRange(parametros);
        return comando;
    }
}

/// <summary>Fábrica de parámetros tipados.</summary>
public static class P
{
    public static SqlParameter Int(string nombre, int? valor) => Crear(nombre, SqlDbType.Int, valor);
    public static SqlParameter Bit(string nombre, bool valor) => Crear(nombre, SqlDbType.Bit, valor);
    public static SqlParameter Fecha(string nombre, DateOnly? valor) =>
        Crear(nombre, SqlDbType.Date, valor?.ToDateTime(TimeOnly.MinValue));
    public static SqlParameter FechaHora(string nombre, DateTime? valor) => Crear(nombre, SqlDbType.DateTime2, valor);
    public static SqlParameter Hora(string nombre, TimeOnly valor) => Crear(nombre, SqlDbType.Time, valor.ToTimeSpan());

    // Size nunca menor que el valor: SqlClient truncaría en silencio.
    public static SqlParameter Texto(string nombre, string? valor)
    {
        var p = Crear(nombre, SqlDbType.NVarChar, valor);
        p.Size = valor?.Length > 4000 ? -1 : 4000;
        return p;
    }

    public static SqlParameter Binario(string nombre, byte[]? valor)
    {
        var p = Crear(nombre, SqlDbType.VarBinary, valor);
        p.Size = -1;
        return p;
    }

    public static SqlParameter Decimal(string nombre, decimal valor, byte precision = 18)
    {
        var p = Crear(nombre, SqlDbType.Decimal, valor);
        p.Precision = precision;
        p.Scale = 2;
        return p;
    }

    /// <summary>Genera @id0, @id1... para una cláusula IN. La lista no puede estar vacía.</summary>
    public static (string Nombres, SqlParameter[] Parametros) Lista(IReadOnlyList<int> ids)
    {
        var parametros = ids.Select((id, i) => Int($"@id{i}", id)).ToArray();
        return (string.Join(", ", parametros.Select(p => p.ParameterName)), parametros);
    }

    private static SqlParameter Crear(string nombre, SqlDbType tipo, object? valor) =>
        new(nombre, tipo) { Value = valor ?? DBNull.Value };
}

public static class LectorExtensions
{
    public static string? TextoONull(this SqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);
    public static DateTime? FechaHoraONull(this SqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetDateTime(i);
    public static DateOnly? FechaONull(this SqlDataReader r, int i) =>
        r.IsDBNull(i) ? null : DateOnly.FromDateTime(r.GetDateTime(i));
}
