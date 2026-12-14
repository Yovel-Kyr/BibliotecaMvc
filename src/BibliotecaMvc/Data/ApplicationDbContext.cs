using BibliotecaMvc.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaMvc.Data;

public class ApplicationDbContext : IdentityDbContext<IdentityUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Autor> Autores => Set<Autor>();
    public DbSet<Libro> Libros => Set<Libro>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Autor>(e =>
        {
            e.Property(a => a.Nombre).HasMaxLength(100).IsRequired();
            e.Property(a => a.Nacionalidad).HasMaxLength(60).IsRequired();
            
            e.HasQueryFilter(a => !a.Eliminado);
        });

        builder.Entity<Libro>(e =>
        {
            e.Property(l => l.Titulo).HasMaxLength(150).IsRequired();
            e.Property(l => l.Isbn).HasMaxLength(13).IsRequired();
            e.Property(l => l.Precio).HasPrecision(10, 2);
            e.HasQueryFilter(l => !l.Eliminado);

            e.HasIndex(l => l.Isbn).IsUnique().HasFilter("\"Eliminado\" = false");

            e.HasOne(l => l.Autor)
             .WithMany(a => a.Libros)
             .HasForeignKey(l => l.AutorId)
             .OnDelete(DeleteBehavior.Restrict);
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
        var eliminados = ChangeTracker.Entries<ISoftDelete>().Where(e => e.State == EntityState.Deleted).ToList();
        foreach (var entry in eliminados)
        {
            entry.State = EntityState.Modified;
            entry.Entity.Eliminado = true;
            entry.Entity.EliminadoEn = DateTime.UtcNow;
        }
    }
}
