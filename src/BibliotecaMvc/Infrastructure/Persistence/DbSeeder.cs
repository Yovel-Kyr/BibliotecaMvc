using Microsoft.AspNetCore.Identity;

namespace BibliotecaMvc.Infrastructure.Persistence;

public static class DbSeeder
{
    public static readonly string[] Roles = { "Admin", "User" };

    public static async Task SeedAsync(IServiceProvider sp, IConfiguration config, string cadena, ILogger logger)
    {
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

        await InicializadorBaseDatos.EjecutarScriptAsync(cadena, "003_seed.sql");
    }
}
