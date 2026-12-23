using Microsoft.EntityFrameworkCore;

namespace BibliotecaMvc.Data;

/// <summary>
/// Actualiza bases ya existentes. Es idempotente y se ejecuta con o sin migraciones.
/// </summary>
public static class EsquemaConfiguracionCatalogo
{
    public static async Task AplicarAsync(ApplicationDbContext db)
    {
        if (!db.Database.IsSqlServer()) return;

        await db.Database.ExecuteSqlRawAsync("""
            IF OBJECT_ID(N'dbo.ConfiguracionesCatalogo', N'U') IS NULL
                CREATE TABLE [dbo].[ConfiguracionesCatalogo] (
                    [Id] int NOT NULL,
                    [PrecioMaximoLibro] decimal(18,2) NOT NULL
                        CONSTRAINT [DF_ConfiguracionesCatalogo_PrecioMaximo] DEFAULT 10.00,
                    [ActualizadoEnUtc] datetime2 NOT NULL,
                    CONSTRAINT [PK_ConfiguracionesCatalogo] PRIMARY KEY ([Id]),
                    CONSTRAINT [CK_ConfiguracionesCatalogo_PrecioMaximo] CHECK ([PrecioMaximoLibro] > 0));

            IF OBJECT_ID(N'dbo.CK_Libros_Precio_Max10', N'C') IS NOT NULL
                ALTER TABLE [dbo].[Libros] DROP CONSTRAINT [CK_Libros_Precio_Max10];

            IF OBJECT_ID(N'dbo.CK_Libros_Precio_NoNegativo', N'C') IS NULL
                ALTER TABLE [dbo].[Libros] ADD CONSTRAINT [CK_Libros_Precio_NoNegativo] CHECK ([Precio] >= 0);
            """);
    }
}