using BibliotecaMvc.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaMvc.Data;

public static class DbSeeder
{
    public static readonly string[] Roles = { "Admin", "User" };

    public static async Task SeedAsync(IServiceProvider sp, IConfiguration config, ILogger logger)
    {
        var db = sp.GetRequiredService<ApplicationDbContext>();
        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();

        foreach (var role in Roles)
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));

        var email = config["Seed:AdminEmail"];
        var password = config["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Seed:AdminEmail / Seed:AdminPassword no definidos: no se crea usuario administrador.");
        }
        else if (await userManager.FindByEmailAsync(email) is null)
        {
            var admin = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
            var result = await userManager.CreateAsync(admin, password);
            if (result.Succeeded) await userManager.AddToRoleAsync(admin, "Admin");
            else logger.LogWarning("No se pudo crear el admin: {Errors}",
                string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        if (!await db.ConfiguracionesCatalogo.AnyAsync(c => c.Id == ConfiguracionCatalogo.IdUnico))
        {
            db.ConfiguracionesCatalogo.Add(new ConfiguracionCatalogo());
            await db.SaveChangesAsync();
        }

        if (!await db.Autores.AnyAsync())
        {
            var garcia = new Autor { Nombre = "Gabriel García Márquez", Nacionalidad = "Colombia", FechaNacimiento = new DateOnly(1927, 3, 6) };
            var icaza = new Autor { Nombre = "Jorge Icaza", Nacionalidad = "Ecuador", FechaNacimiento = new DateOnly(1906, 7, 10) };
            var allende = new Autor { Nombre = "Isabel Allende", Nacionalidad = "Chile", FechaNacimiento = new DateOnly(1942, 8, 2) };

            db.Libros.AddRange(
                new Libro { Titulo = "Cien años de soledad", Isbn = "9780000000011", AnioPublicacion = 1967, Precio = 18.50m, Stock = 12, Autor = garcia },
                new Libro { Titulo = "El amor en los tiempos del cólera", Isbn = "9780000000028", AnioPublicacion = 1985, Precio = 16.00m, Stock = 8, Autor = garcia },
                new Libro { Titulo = "Huasipungo", Isbn = "9780000000035", AnioPublicacion = 1934, Precio = 12.75m, Stock = 5, Autor = icaza },
                new Libro { Titulo = "La casa de los espíritus", Isbn = "9780000000042", AnioPublicacion = 1982, Precio = 17.25m, Stock = 10, Autor = allende },
                new Libro { Titulo = "Eva Luna", Isbn = "9780000000059", AnioPublicacion = 1987, Precio = 14.90m, Stock = 7, Autor = allende },
                new Libro { Titulo = "Crónica de una muerte anunciada", Isbn = "9780000000066", AnioPublicacion = 1981, Precio = 11.00m, Stock = 9, Autor = garcia });
            await db.SaveChangesAsync();
        }
    }
}