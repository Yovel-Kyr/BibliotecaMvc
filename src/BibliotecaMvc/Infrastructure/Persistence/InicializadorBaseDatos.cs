using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace BibliotecaMvc.Infrastructure.Persistence;

/// <summary>Crea la base si falta y ejecuta los scripts idempotentes, reintentando si SQL Server aún no responde.</summary>
public static class InicializadorBaseDatos
{
    private const int Intentos = 12;
    private static readonly TimeSpan Espera = TimeSpan.FromSeconds(5);

    public static async Task AplicarAsync(string cadena, ILogger? logger = null, CancellationToken ct = default)
    {
        for (var intento = 1; ; intento++)
        {
            try
            {
                await CrearBaseAsync(cadena, ct);
                break;
            }
            catch (SqlException ex) when (intento < Intentos)
            {
                logger?.LogWarning("SQL Server no disponible (intento {Intento}/{Total}): {Error}",
                    intento, Intentos, ex.Message);
                await Task.Delay(Espera, ct);
            }
        }

        await EjecutarScriptAsync(cadena, "001_esquema.sql", ct);
        await EjecutarScriptAsync(cadena, "002_trigger_max_libros.sql", ct);
    }

    public static async Task EjecutarScriptAsync(string cadena, string archivo, CancellationToken ct = default)
    {
        var ensamblado = typeof(InicializadorBaseDatos).Assembly;
        var recurso = ensamblado.GetManifestResourceNames().Single(n => n.EndsWith("." + archivo, StringComparison.Ordinal));
        using var lector = new StreamReader(ensamblado.GetManifestResourceStream(recurso)!);
        var script = await lector.ReadToEndAsync(ct);

        await using var conexion = new SqlConnection(cadena);
        await conexion.OpenAsync(ct);

        // GO no es T-SQL: separa lotes del lado del cliente.
        foreach (var lote in Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(lote)) continue;
            await using var comando = new SqlCommand(lote, conexion) { CommandTimeout = 120 };
            await comando.ExecuteNonQueryAsync(ct);
        }
    }

    private static async Task CrearBaseAsync(string cadena, CancellationToken ct)
    {
        var builder = new SqlConnectionStringBuilder(cadena);
        var nombre = builder.InitialCatalog;
        builder.InitialCatalog = "master";

        await using var conexion = new SqlConnection(builder.ConnectionString);
        await conexion.OpenAsync(ct);
        await using var comando = new SqlCommand("""
            IF DB_ID(@nombre) IS NULL
            BEGIN
                DECLARE @sql nvarchar(max) = N'CREATE DATABASE ' + QUOTENAME(@nombre);
                EXEC(@sql);
                SET @sql = N'ALTER DATABASE ' + QUOTENAME(@nombre) + N' SET READ_COMMITTED_SNAPSHOT ON';
                EXEC(@sql);
            END
            """, conexion) { CommandTimeout = 120 };
        comando.Parameters.AddWithValue("@nombre", nombre);
        await comando.ExecuteNonQueryAsync(ct);
    }
}
