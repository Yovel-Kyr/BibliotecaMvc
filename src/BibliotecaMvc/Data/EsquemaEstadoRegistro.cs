using Microsoft.EntityFrameworkCore;

namespace BibliotecaMvc.Data;

public static class EsquemaEstadoRegistro
{
    public static async Task AplicarAsync(ApplicationDbContext db)
    {
        if (!db.Database.IsSqlServer() || db.Database.GetMigrations().Any()) return;

        await db.Database.ExecuteSqlRawAsync("""
            IF COL_LENGTH(N'dbo.Autores', N'Eliminado') IS NOT NULL
            BEGIN
                IF COL_LENGTH(N'dbo.Autores', N'Estado') IS NULL
                    EXEC(N'ALTER TABLE [dbo].[Autores] ADD [Estado] int NOT NULL CONSTRAINT [DF_Autores_Estado] DEFAULT 0');

                EXEC(N'UPDATE [dbo].[Autores] SET [Estado] = 2 WHERE [Eliminado] = 1');

                DECLARE @dfAutores sysname = (
                    SELECT dc.name FROM sys.default_constraints dc
                    JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
                    WHERE dc.parent_object_id = OBJECT_ID(N'dbo.Autores') AND c.name = N'Eliminado');
                IF @dfAutores IS NOT NULL
                    EXEC(N'ALTER TABLE [dbo].[Autores] DROP CONSTRAINT [' + @dfAutores + N']');

                EXEC(N'ALTER TABLE [dbo].[Autores] DROP COLUMN [Eliminado]');
            END
            """);

        await db.Database.ExecuteSqlRawAsync("""
            IF COL_LENGTH(N'dbo.Libros', N'Eliminado') IS NOT NULL
            BEGIN
                IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Libros_Isbn' AND object_id = OBJECT_ID(N'dbo.Libros'))
                    DROP INDEX [IX_Libros_Isbn] ON [dbo].[Libros];

                IF COL_LENGTH(N'dbo.Libros', N'Estado') IS NULL
                    EXEC(N'ALTER TABLE [dbo].[Libros] ADD [Estado] int NOT NULL CONSTRAINT [DF_Libros_Estado] DEFAULT 0');

                EXEC(N'UPDATE [dbo].[Libros] SET [Estado] = 2 WHERE [Eliminado] = 1');

                DECLARE @dfLibros sysname = (
                    SELECT dc.name FROM sys.default_constraints dc
                    JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
                    WHERE dc.parent_object_id = OBJECT_ID(N'dbo.Libros') AND c.name = N'Eliminado');
                IF @dfLibros IS NOT NULL
                    EXEC(N'ALTER TABLE [dbo].[Libros] DROP CONSTRAINT [' + @dfLibros + N']');

                EXEC(N'ALTER TABLE [dbo].[Libros] DROP COLUMN [Eliminado]');
                EXEC(N'CREATE UNIQUE INDEX [IX_Libros_Isbn] ON [dbo].[Libros] ([Isbn]) WHERE [Estado] <> 2');
            END
            """);

        await db.Database.ExecuteSqlRawAsync("""
            IF OBJECT_ID(N'dbo.PoliticasInventario', N'U') IS NULL
                CREATE TABLE [dbo].[PoliticasInventario] (
                    [Id] int NOT NULL PRIMARY KEY,
                    [StockMinimo] int NOT NULL,
                    [ActualizadoEn] datetime2 NOT NULL,
                    [ActualizadoPor] nvarchar(256) NULL);

            IF NOT EXISTS (SELECT 1 FROM [dbo].[PoliticasInventario] WHERE [Id] = 1)
                INSERT INTO [dbo].[PoliticasInventario] ([Id], [StockMinimo], [ActualizadoEn])
                VALUES (1, 10, SYSUTCDATETIME());
            """);

        // Stock mínimo por libro. Los libros existentes heredan el valor global que tenías.
        await db.Database.ExecuteSqlRawAsync("""
            IF COL_LENGTH(N'dbo.Libros', N'StockMinimo') IS NULL
            BEGIN
                DECLARE @min int = ISNULL((SELECT [StockMinimo] FROM [dbo].[PoliticasInventario] WHERE [Id] = 1), 10);
                DECLARE @sql nvarchar(max) =
                    N'ALTER TABLE [dbo].[Libros] ADD [StockMinimo] int NOT NULL CONSTRAINT [DF_Libros_StockMinimo] DEFAULT '
                    + CAST(@min AS nvarchar(12));
                EXEC(@sql);
            END
            """);

        // CREATE OR ALTER TRIGGER
        await db.Database.ExecuteSqlRawAsync("""
            CREATE OR ALTER TRIGGER [dbo].[TR_Libros_MaxPorAutor] ON [dbo].[Libros]
            AFTER INSERT, UPDATE
            AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS (
                    SELECT 1
                    FROM [dbo].[Libros] l
                    INNER JOIN (SELECT DISTINCT [AutorId] FROM inserted) i ON l.[AutorId] = i.[AutorId]
                    WHERE l.[Estado] <> 2
                    GROUP BY l.[AutorId]
                    HAVING COUNT(*) > 5
                )
                BEGIN
                    RAISERROR ('Se ha superado el máximo permitido de 5 libros por autor.', 16, 1);
                    ROLLBACK TRANSACTION;
                END
            END
            """);
    }
}