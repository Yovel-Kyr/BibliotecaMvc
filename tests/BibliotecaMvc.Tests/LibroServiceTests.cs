using BibliotecaMvc.Data;
using BibliotecaMvc.Models;
using BibliotecaMvc.Services;
using BibliotecaMvc.ViewModels;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BibliotecaMvc.Tests;

public class LibroServiceTests
{
    private static (ApplicationDbContext Db, LibroService Svc, int AutorId) Setup()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new ApplicationDbContext(options);
        var autor = new Autor
        {
            Nombre = "Autor de prueba",
            FechaNacimiento = new DateOnly(1950, 1, 1)
        };
        db.Autores.Add(autor);
        db.SaveChanges();
        return (db, new LibroService(db), autor.Id);
    }

    private static LibroInput Input(string titulo, string isbn, int autorId) => new()
    {
        Titulo = titulo, Isbn = isbn, AnioPublicacion = 2000, Precio = 10m, Stock = 1, AutorId = autorId
    };

    [Fact]
    public async Task Create_PersisteLibroConSuAutor()
    {
        var (db, svc, autorId) = Setup();

        var creado = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));
        var leido = await svc.GetAsync(creado.Id);

        Assert.NotNull(leido);
        Assert.Equal("Autor de prueba", leido!.Autor.Nombre);
        Assert.Equal(1, await db.Libros.CountAsync());
    }

    [Fact]
    public async Task Validate_DetectaIsbnDuplicadoYAutorInexistente()
    {
        var (_, svc, autorId) = Setup();
        await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));

        var errores = await svc.ValidateBusinessRulesAsync(Input("Libro B", "1111111111111", 999), null);

        Assert.Contains(nameof(LibroInput.Isbn), errores.Keys);
        Assert.Contains(nameof(LibroInput.AutorId), errores.Keys);
    }

    [Fact]
    public async Task List_FiltraBuscaOrdenaYPagina()
    {
        var (_, svc, autorId) = Setup();
        for (var i = 1; i <= 7; i++)
            await svc.CreateAsync(Input($"Libro {i}", $"{i:D13}", autorId));

        var busqueda = await svc.ListAsync(new LibroQuery("libro 3", null, null, 1, 5));
        Assert.Single(busqueda.Items);

        var pagina2 = await svc.ListAsync(new LibroQuery(null, null, "titulo_desc", 2, 5));
        Assert.Equal(2, pagina2.Items.Count);
        Assert.Equal(2, pagina2.TotalPages);
        Assert.Equal(7, pagina2.TotalCount);
    }

    [Fact]
    public async Task Delete_DevuelveFalseSiNoExiste()
    {
        var (_, svc, _) = Setup();
        Assert.False(await svc.DeleteAsync(12345));
    }

    [Fact]
    public async Task Delete_EsBorradoLogico_YOcultaElLibro()
    {
        var (db, svc, autorId) = Setup();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));

        Assert.True(await svc.DeleteAsync(libro.Id));

        Assert.Null(await svc.GetAsync(libro.Id));
        var fila = await db.Libros.IgnoreQueryFilters().SingleAsync();
        Assert.True(fila.Eliminado);
        Assert.NotNull(fila.EliminadoEn);
    }

    [Fact]
    public async Task Isbn_SePuedeReutilizarTrasBorradoLogico()
    {
        var (_, svc, autorId) = Setup();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));
        await svc.DeleteAsync(libro.Id);

        var errores = await svc.ValidateBusinessRulesAsync(Input("Libro B", "1111111111111", autorId), null);

        Assert.DoesNotContain(nameof(LibroInput.Isbn), errores.Keys);
    }

    [Fact]
    public async Task Restore_DevuelveElLibroAlCatalogo()
    {
        var (_, svc, autorId) = Setup();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));
        await svc.DeleteAsync(libro.Id);
        Assert.Single(await svc.ListDeletedAsync());

        Assert.Equal(RestoreResult.Ok, await svc.RestoreAsync(libro.Id));

        Assert.NotNull(await svc.GetAsync(libro.Id));
        Assert.Empty(await svc.ListDeletedAsync());
    }

    [Fact]
    public async Task Restore_FallaSiElIsbnYaLoUsaOtroLibroActivo()
    {
        var (_, svc, autorId) = Setup();
        var viejo = await svc.CreateAsync(Input("Libro viejo", "1111111111111", autorId));
        await svc.DeleteAsync(viejo.Id);
        await svc.CreateAsync(Input("Libro nuevo", "1111111111111", autorId));

        Assert.Equal(RestoreResult.IsbnDuplicado, await svc.RestoreAsync(viejo.Id));
    }

    [Fact]
    public async Task Restore_FallaSiElAutorSigueEliminado()
    {
        var (db, svc, autorId) = Setup();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));
        await svc.DeleteAsync(libro.Id);

        db.Entry(libro).State = EntityState.Detached;
        db.Autores.Remove(await db.Autores.SingleAsync(a => a.Id == autorId));
        await db.SaveChangesAsync();

        Assert.Equal(RestoreResult.AutorEliminado, await svc.RestoreAsync(libro.Id));
        Assert.Equal(RestoreResult.NoEncontrado, await svc.RestoreAsync(9999));
    }

}