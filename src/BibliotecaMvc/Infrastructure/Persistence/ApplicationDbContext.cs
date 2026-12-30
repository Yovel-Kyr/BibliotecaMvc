using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaMvc.Infrastructure.Persistence;

/// <summary>
/// Solo ASP.NET Core Identity (usuarios, roles, contraseñas, bloqueo).
/// El catálogo y la disponibilidad usan SQL explícito (SqlDb); el esquema está en Scripts/*.sql.
/// </summary>
public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(e =>
        {
            e.Property(u => u.NombreCompleto).HasMaxLength(ApplicationUser.NombreMaximo);
            e.Property(u => u.AcercaDe).HasMaxLength(ApplicationUser.AcercaDeMaximo);
            e.Property(u => u.AvatarPreset).HasMaxLength(20);
            e.Property(u => u.AvatarMimeType).HasMaxLength(30);
        });
    }
}
