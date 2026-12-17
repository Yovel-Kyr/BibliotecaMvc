using Microsoft.EntityFrameworkCore;

namespace BibliotecaMvc.Data;

public static class EsquemaEstadoRegistro
{
    public static async Task AplicarAsync(ApplicationDbContext db)
    {
        if (!db.Database.IsNpgsql() || db.Database.GetMigrations().Any()) return;

        await db.Database.ExecuteSqlRawAsync("""
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = current_schema() AND table_name = 'Autores' AND column_name = 'Eliminado') THEN
                    ALTER TABLE "Autores" ADD COLUMN IF NOT EXISTS "Estado" integer NOT NULL DEFAULT 0;
                    UPDATE "Autores" SET "Estado" = 2 WHERE "Eliminado";
                    ALTER TABLE "Autores" DROP COLUMN "Eliminado";
                END IF;

                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = current_schema() AND table_name = 'Libros' AND column_name = 'Eliminado') THEN
                    DROP INDEX IF EXISTS "IX_Libros_Isbn";
                    ALTER TABLE "Libros" ADD COLUMN IF NOT EXISTS "Estado" integer NOT NULL DEFAULT 0;
                    UPDATE "Libros" SET "Estado" = 2 WHERE "Eliminado";
                    ALTER TABLE "Libros" DROP COLUMN "Eliminado";
                    CREATE UNIQUE INDEX "IX_Libros_Isbn" ON "Libros" ("Isbn") WHERE "Estado" <> 2;
                END IF;
            END $$;
            """);
    }
}