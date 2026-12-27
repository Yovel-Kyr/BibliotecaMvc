using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace BibliotecaMvc.Data;

public static class InicializadorBaseDatos
{
    public static async Task AplicarAsync(ApplicationDbContext db)
    {
        if (!db.Database.IsSqlServer())
        {
            await db.Database.EnsureCreatedAsync();
            return;
        }

        var creador = db.GetService<IRelationalDatabaseCreator>();
        if (!await creador.ExistsAsync()) await creador.CreateAsync();

        // No se usa EnsureCreated: omitiría las tablas si solo existiera __EFMigrationsHistory.
        var existe = await db.Database
            .SqlQueryRaw<int>("SELECT CASE WHEN OBJECT_ID(N'dbo.AspNetUsers', N'U') IS NULL THEN 0 ELSE 1 END AS [Value]")
            .ToListAsync();
        if (existe[0] == 0) await creador.CreateTablesAsync();

        await EsquemaEstadoRegistro.AplicarAsync(db);
        await EsquemaConfiguracionCatalogo.AplicarAsync(db);
        await db.Database.MigrateAsync();
    }
}