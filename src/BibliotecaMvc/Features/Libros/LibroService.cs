using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;

namespace BibliotecaMvc.Features.Libros;

public class LibroService : ILibroService
{
    private const string Columnas = """
        SELECT l.Id, l.Titulo, l.Isbn, l.AnioPublicacion, l.Precio, l.Stock, l.StockMinimo, l.AutorId, l.Estado, l.EliminadoEn,
               a.Nombre, a.Nacionalidad, a.FechaNacimiento, a.Estado, a.EliminadoEn
        FROM dbo.Libros l
        INNER JOIN dbo.Autores a ON a.Id = l.AutorId
        """;

    private readonly SqlDb _db;
    public LibroService(SqlDb db) => _db = db;

    public async Task<PaginatedList<Libro>> ListAsync(LibroQuery q)
    {
        // Solo se concatenan fragmentos constantes; los valores van como parámetros.
        var filtros = new List<string> { "l.Estado <> 2", "a.Estado <> 2" };
        var term = string.IsNullOrWhiteSpace(q.Search) ? null : q.Search.Trim().ToLower();
        if (q.SoloActivos) filtros.Add("l.Estado = 0");
        if (term is not null)
            filtros.Add("(CHARINDEX(@term, LOWER(l.Titulo)) > 0 OR CHARINDEX(@term, l.Isbn) > 0 OR CHARINDEX(@term, LOWER(a.Nombre)) > 0)");
        if (q.AutorId.HasValue) filtros.Add("l.AutorId = @autorId");
        var where = " WHERE " + string.Join(" AND ", filtros);

        SqlParameter[] Parametros() => new[] { P.Texto("@term", term), P.Int("@autorId", q.AutorId) };

        var total = await _db.EscalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.Libros l INNER JOIN dbo.Autores a ON a.Id = l.AutorId" + where,
            default, Parametros());

        var tamano = Math.Clamp(q.PageSize, 1, 50);
        var paginas = Math.Max(1, (int)Math.Ceiling(total / (double)tamano));
        var pagina = Math.Clamp(q.Page, 1, paginas);

        // Lista blanca: el texto del usuario nunca llega al ORDER BY.
        var orden = q.Sort switch
        {
            "titulo_desc" => "l.Titulo DESC",
            "precio" => "l.Precio",
            "precio_desc" => "l.Precio DESC",
            "anio" => "l.AnioPublicacion",
            "anio_desc" => "l.AnioPublicacion DESC",
            _ => "l.Titulo"
        };

        var items = await _db.ConsultarAsync(
            $"{Columnas}{where} ORDER BY {orden}, l.Id OFFSET @saltar ROWS FETCH NEXT @tomar ROWS ONLY",
            Mapear, default,
            Parametros().Append(P.Int("@saltar", (pagina - 1) * tamano)).Append(P.Int("@tomar", tamano)).ToArray());

        return new PaginatedList<Libro>(items, total, pagina, paginas);
    }

    public async Task<Libro?> GetAsync(int id) =>
        (await _db.ConsultarAsync($"{Columnas} WHERE l.Id = @id AND l.Estado <> 2 AND a.Estado <> 2",
            Mapear, default, P.Int("@id", id))).FirstOrDefault();

    public async Task<Libro> CreateAsync(LibroInput input)
    {
        var libro = new Libro
        {
            Titulo = input.Titulo.Trim(),
            Isbn = input.Isbn,
            AnioPublicacion = AnioValido(input),
            Precio = input.Precio!.Value,
            Stock = input.Stock!.Value,
            AutorId = input.AutorId!.Value,
            Estado = EstadoRegistro.Activo
        };
        libro.StockMinimo = input.StockMinimo ?? libro.StockMinimo;

        // SCOPE_IDENTITY y no OUTPUT: la tabla tiene un trigger.
        libro.Id = await _db.EscalarAsync<int>("""
            INSERT INTO dbo.Libros (Titulo, Isbn, AnioPublicacion, Precio, Stock, StockMinimo, AutorId, Estado)
            VALUES (@titulo, @isbn, @anio, @precio, @stock, @stockMinimo, @autorId, 0);
            SELECT CAST(SCOPE_IDENTITY() AS int);
            """, default,
            P.Texto("@titulo", libro.Titulo), P.Texto("@isbn", libro.Isbn), P.Int("@anio", libro.AnioPublicacion),
            P.Decimal("@precio", libro.Precio, 10), P.Int("@stock", libro.Stock),
            P.Int("@stockMinimo", libro.StockMinimo), P.Int("@autorId", libro.AutorId));
        return libro;
    }

    public async Task<bool> UpdateAsync(int id, LibroInput input)
    {
        int? estado = input.Estado is { } e && e.EsEditable() ? (int)e : null;

        return await _db.EjecutarAsync("""
            UPDATE dbo.Libros
            SET Titulo = @titulo, Isbn = @isbn, AnioPublicacion = @anio, Precio = @precio, Stock = @stock,
                StockMinimo = COALESCE(@stockMinimo, StockMinimo), AutorId = @autorId,
                Estado = COALESCE(@estado, Estado)
            WHERE Id = @id AND Estado <> 2
            """, default,
            P.Int("@id", id), P.Texto("@titulo", input.Titulo.Trim()), P.Texto("@isbn", input.Isbn),
            P.Int("@anio", AnioValido(input)), P.Decimal("@precio", input.Precio!.Value, 10),
            P.Int("@stock", input.Stock!.Value), P.Int("@stockMinimo", input.StockMinimo),
            P.Int("@autorId", input.AutorId!.Value), P.Int("@estado", estado)) > 0;
    }

    public async Task<bool> ActivarAsync(int id) =>
        await _db.EjecutarAsync("UPDATE dbo.Libros SET Estado = 0 WHERE Id = @id AND Estado = 1",
            default, P.Int("@id", id)) > 0;

    public async Task<bool> DeleteAsync(int id) =>
        (await DeleteManyAsync(new[] { id })).NoEncontrados == 0;

    // Activo -> Inactivo; Inactivo -> Papelera (borrado lógico). Todo o nada.
    public async Task<ResumenEliminacion> DeleteManyAsync(IEnumerable<int> ids)
    {
        var pedidos = ids.Distinct().ToList();
        if (pedidos.Count == 0) return new ResumenEliminacion(0, 0);
        var (nombres, parametros) = P.Lista(pedidos);

        // Primero los ya inactivos, para no eliminar los que se inactivan en este mismo lote.
        var (inactivados, eliminados) = (await _db.ConsultarAsync($"""
            SET XACT_ABORT ON;
            DECLARE @inactivados int, @eliminados int;
            BEGIN TRANSACTION;
            UPDATE dbo.Libros SET Estado = 2, EliminadoEn = SYSUTCDATETIME() WHERE Id IN ({nombres}) AND Estado = 1;
            SET @eliminados = @@ROWCOUNT;
            UPDATE dbo.Libros SET Estado = 1 WHERE Id IN ({nombres}) AND Estado = 0;
            SET @inactivados = @@ROWCOUNT;
            COMMIT TRANSACTION;
            SELECT @inactivados, @eliminados;
            """, r => (r.GetInt32(0), r.GetInt32(1)), default, parametros))[0];

        return new ResumenEliminacion(inactivados, eliminados, pedidos.Count - inactivados - eliminados);
    }

    public Task<List<Libro>> ListDeletedAsync() =>
        _db.ConsultarAsync($"{Columnas} WHERE l.Estado = 2 ORDER BY l.EliminadoEn DESC", Mapear);

    public async Task<RestoreResult> RestoreAsync(int id)
    {
        var libro = (await _db.ConsultarAsync($"{Columnas} WHERE l.Id = @id AND l.Estado = 2",
            Mapear, default, P.Int("@id", id))).FirstOrDefault();
        if (libro is null) return RestoreResult.NoEncontrado;

        if (libro.Autor.Estado == EstadoRegistro.Eliminado) return RestoreResult.AutorEliminado;
        if (libro.Autor.Estado != EstadoRegistro.Activo) return RestoreResult.AutorInactivo;

        if (await IsbnEnUsoAsync(libro.Isbn, null)) return RestoreResult.IsbnDuplicado;

        try
        {
            var filas = await _db.EjecutarAsync(
                "UPDATE dbo.Libros SET Estado = 0, EliminadoEn = NULL WHERE Id = @id AND Estado = 2",
                default, P.Int("@id", id));
            return filas > 0 ? RestoreResult.Ok : RestoreResult.NoEncontrado;
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627) // índice único: carrera con otro alta
        {
            return RestoreResult.IsbnDuplicado;
        }
    }

    public async Task<bool> EliminarPermanenteAsync(int id) =>
        await _db.EjecutarAsync("DELETE FROM dbo.Libros WHERE Id = @id AND Estado = 2",
            default, P.Int("@id", id)) > 0;

    public async Task<Dictionary<string, string>> ValidateBusinessRulesAsync(LibroInput input, int? excludeId)
    {
        var errors = new Dictionary<string, string>();

        if (await IsbnEnUsoAsync(input.Isbn, excludeId))
            errors[nameof(LibroInput.Isbn)] = "Ya existe un libro con ese ISBN.";

        if (input.Estado is { } estado && !estado.EsEditable())
            errors[nameof(LibroInput.Estado)] = "El estado solo puede ser Activo o Inactivo.";

        var estadoAutor = input.AutorId is null ? null : await _db.EscalarAsync<int?>(
            "SELECT Estado FROM dbo.Autores WHERE Id = @id AND Estado <> 2", default, P.Int("@id", input.AutorId));

        if (estadoAutor is null)
        {
            errors[nameof(LibroInput.AutorId)] = "El autor seleccionado no existe.";
        }
        else if (estadoAutor != (int)EstadoRegistro.Activo)
        {
            var conservaAutor = excludeId.HasValue && await _db.EscalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.Libros WHERE Id = @id AND AutorId = @autorId AND Estado <> 2",
                default, P.Int("@id", excludeId), P.Int("@autorId", input.AutorId)) > 0;
            if (!conservaAutor)
                errors[nameof(LibroInput.AutorId)] = "Solo se pueden asociar libros a autores activos.";
        }

        return errors;
    }

    public async Task<SelectList> AutoresSelectListAsync(int? selectedId = null, bool soloActivos = true)
    {
        var autores = await _db.ConsultarAsync("""
            SELECT Id, CASE WHEN Estado = 0 THEN Nombre ELSE Nombre + N' (inactivo)' END
            FROM dbo.Autores
            WHERE Estado <> 2 AND (@soloActivos = 0 OR Estado = 0 OR Id = @seleccionado)
            ORDER BY Nombre
            """, r => new { Id = r.GetInt32(0), Nombre = r.GetString(1) }, default,
            P.Bit("@soloActivos", soloActivos), P.Int("@seleccionado", selectedId));
        return new SelectList(autores, "Id", "Nombre", selectedId);
    }

    // Última barrera antes de escribir, además de los atributos de validación.
    private static int AnioValido(LibroInput input) =>
        input.AnioPublicacion is { } anio && anio <= DateTime.Today.Year
            ? anio
            : throw new ArgumentOutOfRangeException(nameof(input), "El año de publicación no es válido.");

    private async Task<bool> IsbnEnUsoAsync(string isbn, int? excluir) =>
        await _db.EscalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.Libros WHERE Isbn = @isbn AND Estado <> 2 AND (@excluir IS NULL OR Id <> @excluir)",
            default, P.Texto("@isbn", isbn), P.Int("@excluir", excluir)) > 0;

    private static Libro Mapear(SqlDataReader r) => new()
    {
        Id = r.GetInt32(0),
        Titulo = r.GetString(1),
        Isbn = r.GetString(2),
        AnioPublicacion = r.GetInt32(3),
        Precio = r.GetDecimal(4),
        Stock = r.GetInt32(5),
        StockMinimo = r.GetInt32(6),
        AutorId = r.GetInt32(7),
        Estado = (EstadoRegistro)r.GetInt32(8),
        EliminadoEn = r.FechaHoraONull(9),
        Autor = new Autor
        {
            Id = r.GetInt32(7),
            Nombre = r.GetString(10),
            Nacionalidad = r.GetString(11),
            FechaNacimiento = r.FechaONull(12),
            Estado = (EstadoRegistro)r.GetInt32(13),
            EliminadoEn = r.FechaHoraONull(14)
        }
    };
}
