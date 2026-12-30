using Microsoft.Data.SqlClient;

namespace BibliotecaMvc.Features.Autores;

public interface IAutorService
{
    Task<List<Autor>> ListarAsync(bool soloActivos, CancellationToken ct = default);
    Task<List<AutorResumenDto>> ResumenAsync(bool soloActivos, int? id = null, CancellationToken ct = default);
    Task<Autor?> ObtenerAsync(int id, CancellationToken ct = default);
    Task CrearAsync(Autor autor, CancellationToken ct = default);
    Task<bool> ActualizarAsync(int id, string nombre, string nacionalidad, DateOnly? nacimiento,
        EstadoRegistro? estado = null, CancellationToken ct = default);
    /// <summary>null: no existe; false: ya estaba activo.</summary>
    Task<bool?> ActivarAsync(int id, CancellationToken ct = default);
    Task<ResumenEliminacion> EliminarAsync(IEnumerable<int> ids, CancellationToken ct = default);
    Task<List<Autor>> ListarEliminadosAsync(CancellationToken ct = default);
    /// <summary>Devuelve el nombre, o null si no estaba en la papelera.</summary>
    Task<string?> RestaurarAsync(int id, CancellationToken ct = default);
    /// <summary>Nombre null: no está en papelera. Borrado false: tiene libros asociados.</summary>
    Task<(string? Nombre, bool Borrado)> EliminarPermanenteAsync(int id, CancellationToken ct = default);
}

public class AutorService : IAutorService
{
    private const string Columnas = "SELECT Id, Nombre, Nacionalidad, FechaNacimiento, Estado, EliminadoEn FROM dbo.Autores";

    private readonly SqlDb _db;

    public AutorService(SqlDb db) => _db = db;

    public async Task<List<Autor>> ListarAsync(bool soloActivos, CancellationToken ct = default)
    {
        var autores = await _db.ConsultarAsync(
            $"{Columnas} WHERE Estado <> 2 AND (@soloActivos = 0 OR Estado = 0) ORDER BY Nombre",
            Mapear, ct, P.Bit("@soloActivos", soloActivos));

        var libros = await _db.ConsultarAsync("""
            SELECT Id, Titulo, Isbn, AnioPublicacion, Precio, Stock, StockMinimo, AutorId, Estado
            FROM dbo.Libros
            WHERE Estado <> 2 AND (@soloActivos = 0 OR Estado = 0)
            """, r => new Libro
        {
            Id = r.GetInt32(0), Titulo = r.GetString(1), Isbn = r.GetString(2), AnioPublicacion = r.GetInt32(3),
            Precio = r.GetDecimal(4), Stock = r.GetInt32(5), StockMinimo = r.GetInt32(6),
            AutorId = r.GetInt32(7), Estado = (EstadoRegistro)r.GetInt32(8)
        }, ct, P.Bit("@soloActivos", soloActivos));

        var porAutor = libros.ToLookup(l => l.AutorId);
        foreach (var autor in autores)
            foreach (var libro in porAutor[autor.Id])
            {
                libro.Autor = autor;
                autor.Libros.Add(libro);
            }
        return autores;
    }

    public Task<List<AutorResumenDto>> ResumenAsync(bool soloActivos, int? id = null, CancellationToken ct = default) =>
        _db.ConsultarAsync("""
            SELECT a.Id, a.Nombre, a.Nacionalidad, a.FechaNacimiento, a.Estado,
                   (SELECT COUNT(*) FROM dbo.Libros l
                    WHERE l.AutorId = a.Id AND l.Estado <> 2 AND (@soloActivos = 0 OR l.Estado = 0))
            FROM dbo.Autores a
            WHERE a.Estado <> 2 AND (@soloActivos = 0 OR a.Estado = 0) AND (@id IS NULL OR a.Id = @id)
            ORDER BY a.Nombre
            """, r => new AutorResumenDto(r.GetInt32(0), r.GetString(1), r.GetString(2), r.FechaONull(3),
                (EstadoRegistro)r.GetInt32(4), r.GetInt32(5)),
            ct, P.Bit("@soloActivos", soloActivos), P.Int("@id", id));

    public async Task<Autor?> ObtenerAsync(int id, CancellationToken ct = default) =>
        (await _db.ConsultarAsync($"{Columnas} WHERE Id = @id AND Estado <> 2", Mapear, ct, P.Int("@id", id)))
        .FirstOrDefault();

    public async Task CrearAsync(Autor autor, CancellationToken ct = default)
    {
        autor.Estado = EstadoRegistro.Activo;
        autor.Id = await _db.EscalarAsync<int>("""
            INSERT INTO dbo.Autores (Nombre, Nacionalidad, FechaNacimiento, Estado)
            VALUES (@nombre, @nacionalidad, @nacimiento, 0);
            SELECT CAST(SCOPE_IDENTITY() AS int);
            """, ct,
            P.Texto("@nombre", autor.Nombre), P.Texto("@nacionalidad", autor.Nacionalidad),
            P.Fecha("@nacimiento", autor.FechaNacimiento));
    }

    public async Task<bool> ActualizarAsync(int id, string nombre, string nacionalidad, DateOnly? nacimiento,
        EstadoRegistro? estado = null, CancellationToken ct = default) =>
        await _db.EjecutarAsync("""
            UPDATE dbo.Autores
            SET Nombre = @nombre, Nacionalidad = @nacionalidad, FechaNacimiento = @nacimiento,
                Estado = COALESCE(@estado, Estado)
            WHERE Id = @id AND Estado <> 2
            """, ct,
            P.Int("@id", id), P.Texto("@nombre", nombre), P.Texto("@nacionalidad", nacionalidad),
            P.Fecha("@nacimiento", nacimiento), P.Int("@estado", (int?)estado)) > 0;

    public async Task<bool?> ActivarAsync(int id, CancellationToken ct = default)
    {
        var filas = await _db.EjecutarAsync("UPDATE dbo.Autores SET Estado = 0 WHERE Id = @id AND Estado = 1",
            ct, P.Int("@id", id));
        if (filas > 0) return true;
        return await ObtenerAsync(id, ct) is null ? null : false;
    }

    // Activo -> Inactivo; Inactivo sin libros -> Papelera; Inactivo con libros -> omitido.
    public async Task<ResumenEliminacion> EliminarAsync(IEnumerable<int> ids, CancellationToken ct = default)
    {
        var pedidos = ids.Distinct().ToList();
        if (pedidos.Count == 0) return new ResumenEliminacion(0, 0);
        var (nombres, parametros) = P.Lista(pedidos);

        var (inactivados, eliminados, omitidos) = (await _db.ConsultarAsync($"""
            SET XACT_ABORT ON;
            DECLARE @inactivados int, @eliminados int, @omitidos int;
            BEGIN TRANSACTION;
            UPDATE a SET Estado = 2, EliminadoEn = SYSUTCDATETIME()
            FROM dbo.Autores a
            WHERE a.Id IN ({nombres}) AND a.Estado = 1
              AND NOT EXISTS (SELECT 1 FROM dbo.Libros l WITH (HOLDLOCK) WHERE l.AutorId = a.Id AND l.Estado <> 2);
            SET @eliminados = @@ROWCOUNT;
            SELECT @omitidos = COUNT(*) FROM dbo.Autores WHERE Id IN ({nombres}) AND Estado = 1;
            UPDATE dbo.Autores SET Estado = 1 WHERE Id IN ({nombres}) AND Estado = 0;
            SET @inactivados = @@ROWCOUNT;
            COMMIT TRANSACTION;
            SELECT @inactivados, @eliminados, @omitidos;
            """, r => (r.GetInt32(0), r.GetInt32(1), r.GetInt32(2)), ct, parametros))[0];

        return new ResumenEliminacion(inactivados, eliminados,
            pedidos.Count - inactivados - eliminados - omitidos, omitidos);
    }

    public Task<List<Autor>> ListarEliminadosAsync(CancellationToken ct = default) =>
        _db.ConsultarAsync($"{Columnas} WHERE Estado = 2 ORDER BY EliminadoEn DESC", Mapear, ct);

    public async Task<string?> RestaurarAsync(int id, CancellationToken ct = default)
    {
        var nombre = await NombreEnPapeleraAsync(id, ct);
        if (nombre is null) return null;

        var filas = await _db.EjecutarAsync(
            "UPDATE dbo.Autores SET Estado = 0, EliminadoEn = NULL WHERE Id = @id AND Estado = 2",
            ct, P.Int("@id", id));
        return filas > 0 ? nombre : null;
    }

    public async Task<(string? Nombre, bool Borrado)> EliminarPermanenteAsync(int id, CancellationToken ct = default)
    {
        var nombre = await NombreEnPapeleraAsync(id, ct);
        if (nombre is null) return (null, false);

        // La FK también lo impide; NOT EXISTS evita provocar la excepción.
        var filas = await _db.EjecutarAsync("""
            DELETE FROM dbo.Autores
            WHERE Id = @id AND Estado = 2
              AND NOT EXISTS (SELECT 1 FROM dbo.Libros WHERE AutorId = @id)
            """, ct, P.Int("@id", id));
        return (nombre, filas > 0);
    }

    private Task<string?> NombreEnPapeleraAsync(int id, CancellationToken ct) =>
        _db.EscalarAsync<string>("SELECT Nombre FROM dbo.Autores WHERE Id = @id AND Estado = 2", ct, P.Int("@id", id));

    private static Autor Mapear(SqlDataReader r) => new()
    {
        Id = r.GetInt32(0),
        Nombre = r.GetString(1),
        Nacionalidad = r.GetString(2),
        FechaNacimiento = r.FechaONull(3),
        Estado = (EstadoRegistro)r.GetInt32(4),
        EliminadoEn = r.FechaHoraONull(5)
    };
}
