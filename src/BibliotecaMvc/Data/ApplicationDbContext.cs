using BibliotecaMvc.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaMvc.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Autor> Autores => Set<Autor>();
    public DbSet<Libro> Libros => Set<Libro>();
    public DbSet<PoliticaInventario> PoliticasInventario => Set<PoliticaInventario>();
    public DbSet<DisponibilidadApi> DisponibilidadApis => Set<DisponibilidadApi>();
    public DbSet<AjusteDisponibilidad> AjustesDisponibilidad => Set<AjusteDisponibilidad>();
    public DbSet<ConfiguracionCatalogo> ConfiguracionesCatalogo => Set<ConfiguracionCatalogo>();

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

        builder.Entity<Autor>(e =>
        {
            e.Property(a => a.Nombre).HasMaxLength(100).IsRequired();
            e.Property(a => a.Nacionalidad).HasMaxLength(60).IsRequired();

            e.HasQueryFilter(a => a.Estado != EstadoRegistro.Eliminado);

            e.ToTable(t => t.HasTrigger("TR_Autores"));
        });

        builder.Entity<PoliticaInventario>(e =>
        {
            e.Property(p => p.Id).ValueGeneratedNever();
            e.Property(p => p.ActualizadoPor).HasMaxLength(256);
        });

        builder.Entity<ConfiguracionCatalogo>(e =>
        {
            e.Property(c => c.Id).ValueGeneratedNever();
            e.Property(c => c.PrecioMaximoLibro)
             .HasPrecision(18, 2)
             .HasDefaultValue(ConfiguracionCatalogo.PrecioMaximoPorDefecto);

            e.ToTable(t => t.HasCheckConstraint(
                "CK_ConfiguracionesCatalogo_PrecioMaximo", "[PrecioMaximoLibro] > 0"));
        });

        builder.Entity<AjusteDisponibilidad>(e =>
        {
            e.Property(a => a.Id).ValueGeneratedNever();
            e.Property(a => a.ZonaHoraria).HasMaxLength(100).IsRequired();
            e.Property(a => a.ActualizadoPor).HasMaxLength(256);
        });

        builder.Entity<DisponibilidadApi>(e =>
        {
            e.Property(d => d.Clave).HasMaxLength(50).IsRequired();
            e.Property(d => d.Nombre).HasMaxLength(100).IsRequired();
            e.Property(d => d.ActualizadoPor).HasMaxLength(256);
            e.HasIndex(d => d.Clave).IsUnique();
        });

        builder.Entity<Libro>(e =>
        {
            e.Property(l => l.Titulo).HasMaxLength(150).IsRequired();
            e.Property(l => l.Isbn).HasMaxLength(13).IsRequired();
            e.Property(l => l.Precio).HasPrecision(10, 2);
            e.HasQueryFilter(l => l.Estado != EstadoRegistro.Eliminado);

            e.HasIndex(l => l.Isbn).IsUnique()
             .HasFilter($"[Estado] <> {(int)EstadoRegistro.Eliminado}");

            e.HasOne(l => l.Autor)
             .WithMany(a => a.Libros)
             .HasForeignKey(l => l.AutorId)
             .OnDelete(DeleteBehavior.Restrict);

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Libros_Precio_NoNegativo", "[Precio] >= 0");
                t.HasCheckConstraint("CK_Libros_Stock_NoNegativo", "[Stock] >= 0");
                t.HasTrigger("TR_Libros");
            });
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AplicarBorradoLogico();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        AplicarBorradoLogico();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void AplicarBorradoLogico()
    {
        var eliminados = ChangeTracker.Entries<ISoftDelete>()
            .Where(e => e.State == EntityState.Deleted && e.Entity.Estado != EstadoRegistro.Eliminado)
            .ToList();

        foreach (var entry in eliminados)
        {
            entry.State = EntityState.Modified;
            entry.Entity.Estado = EstadoRegistro.Eliminado;
            entry.Entity.EliminadoEn = DateTime.UtcNow;
        }
    }
}