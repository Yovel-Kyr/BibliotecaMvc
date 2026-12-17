using BibliotecaMvc.Data;
using BibliotecaMvc.Models;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaMvc.Disponibilidad;

public static class DisponibilidadInicializador
{
    public static async Task InicializarAsync(IServiceProvider sp)
    {
        var db = sp.GetRequiredService<ApplicationDbContext>();

        if (db.Database.IsSqlServer() && !db.Database.GetMigrations().Any())
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.DisponibilidadApis', N'U') IS NULL
                BEGIN
                    CREATE TABLE [dbo].[DisponibilidadApis] (
                        [Id] int NOT NULL IDENTITY(1,1),
                        [Clave] nvarchar(50) NOT NULL,
                        [Nombre] nvarchar(100) NOT NULL,
                        [HoraInicio] time NOT NULL,
                        [HoraFin] time NOT NULL,
                        [RestriccionActiva] bit NOT NULL,
                        [ActualizadoEn] datetime2 NULL,
                        [ActualizadoPor] nvarchar(256) NULL,
                        CONSTRAINT [PK_DisponibilidadApis] PRIMARY KEY ([Id])
                    );
                    CREATE UNIQUE INDEX [IX_DisponibilidadApis_Clave] ON [dbo].[DisponibilidadApis] ([Clave]);
                END;

                IF OBJECT_ID(N'dbo.AjustesDisponibilidad', N'U') IS NULL
                BEGIN
                    CREATE TABLE [dbo].[AjustesDisponibilidad] (
                        [Id] int NOT NULL,
                        [ZonaHoraria] nvarchar(100) NOT NULL,
                        [ActualizadoEn] datetime2 NULL,
                        [ActualizadoPor] nvarchar(256) NULL,
                        CONSTRAINT [PK_AjustesDisponibilidad] PRIMARY KEY ([Id])
                    );
                END;
                """);

        var existentes = await db.DisponibilidadApis.Select(d => d.Clave).ToListAsync();

        foreach (var m in sp.GetRequiredService<RegistroModulos>().Modulos.Values)
            if (!existentes.Contains(m.Clave))
                db.DisponibilidadApis.Add(new DisponibilidadApi
                {
                    Clave = m.Clave,
                    Nombre = m.Nombre,
                    HoraInicio = new TimeOnly(8, 0),
                    HoraFin = new TimeOnly(18, 0),
                    RestriccionActiva = false
                });

        await db.SaveChangesAsync();
    }
}