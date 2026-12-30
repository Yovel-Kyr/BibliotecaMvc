namespace BibliotecaMvc.Features.Libros;

public class StockMinimoService
{
    private readonly SqlDb _db;
    public StockMinimoService(SqlDb db) => _db = db;

    public async Task<int> ObtenerAsync() =>
        await _db.EscalarAsync<int?>("SELECT StockMinimo FROM dbo.PoliticasInventario WHERE Id = 1") ?? 10;

    public Task GuardarAsync(int valor, string? usuario) =>
        _db.EjecutarAsync("""
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            UPDATE dbo.PoliticasInventario WITH (UPDLOCK, SERIALIZABLE)
            SET StockMinimo = @valor, ActualizadoEn = SYSUTCDATETIME(), ActualizadoPor = @usuario
            WHERE Id = 1;
            IF @@ROWCOUNT = 0
                INSERT INTO dbo.PoliticasInventario (Id, StockMinimo, ActualizadoEn, ActualizadoPor)
                VALUES (1, @valor, SYSUTCDATETIME(), @usuario);
            COMMIT TRANSACTION;
            """, default, P.Int("@valor", Math.Max(0, valor)), P.Texto("@usuario", usuario));
}
