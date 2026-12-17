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

    private static async Task EnviarAPapeleraAsync(LibroService svc, int id)
    {
        await svc.DeleteAsync(id);
        await svc.DeleteAsync(id);
    }

    [Fact]
    public async Task Create_PersisteLibroConSuAutor()
    {
        var (db, svc, autorId) = Setup();

        var creado = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));
        var leido = await svc.GetAsync(creado.Id);

        Assert.NotNull(leido);
        Assert.Equal("Autor de prueba", leido!.Autor.Nombre);
        Assert.Equal(EstadoRegistro.Activo, leido.Estado);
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
    public async Task Validate_SoloPermiteAutoresActivos_PeroConservaElAutorActualAlEditar()
    {
        var (db, svc, autorId) = Setup();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));

        (await db.Autores.SingleAsync()).Estado = EstadoRegistro.Inactivo;
        await db.SaveChangesAsync();

        var nuevo = await svc.ValidateBusinessRulesAsync(Input("Libro B", "2222222222222", autorId), null);
        Assert.Contains(nameof(LibroInput.AutorId), nuevo.Keys);

        var edicion = await svc.ValidateBusinessRulesAsync(Input("Libro A", "1111111111111", autorId), libro.Id);
        Assert.DoesNotContain(nameof(LibroInput.AutorId), edicion.Keys);
    }

    [Fact]
    public async Task Validate_RechazaEstadoEliminadoEnEdicion()
    {
        var (_, svc, autorId) = Setup();
        var input = Input("Libro A", "1111111111111", autorId);
        input.Estado = EstadoRegistro.Eliminado;

        var errores = await svc.ValidateBusinessRulesAsync(input, null);

        Assert.Contains(nameof(LibroInput.Estado), errores.Keys);
    }

    [Fact]
    public async Task Update_PermiteCambiarEntreActivoEInactivo()
    {
        var (_, svc, autorId) = Setup();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));

        var input = Input("Libro A", "1111111111111", autorId);
        input.Estado = EstadoRegistro.Inactivo;
        Assert.True(await svc.UpdateAsync(libro.Id, input));
        Assert.Equal(EstadoRegistro.Inactivo, (await svc.GetAsync(libro.Id))!.Estado);

        input.Estado = EstadoRegistro.Activo;
        Assert.True(await svc.UpdateAsync(libro.Id, input));
        Assert.Equal(EstadoRegistro.Activo, (await svc.GetAsync(libro.Id))!.Estado);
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
    public async Task List_SoloActivos_OcultaLosInactivos()
    {
        var (_, svc, autorId) = Setup();
        var a = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));
        await svc.CreateAsync(Input("Libro B", "2222222222222", autorId));
        await svc.DeleteAsync(a.Id); // Inactivo

        var todos = await svc.ListAsync(new LibroQuery(null, null, null, 1, 10));
        var activos = await svc.ListAsync(new LibroQuery(null, null, null, 1, 10, SoloActivos: true));

        Assert.Equal(2, todos.TotalCount);
        Assert.Equal(1, activos.TotalCount);
    }

    [Fact]
    public async Task Delete_DevuelveFalseSiNoExiste()
    {
        var (_, svc, _) = Setup();
        Assert.False(await svc.DeleteAsync(12345));
    }

    [Fact]
    public async Task Delete_EsEnDosPasos_ActivoInactivoEliminado()
    {
        var (db, svc, autorId) = Setup();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));

        
        Assert.True(await svc.DeleteAsync(libro.Id));
        Assert.Equal(EstadoRegistro.Inactivo, (await svc.GetAsync(libro.Id))!.Estado);
        Assert.Empty(await svc.ListDeletedAsync());

        
        Assert.True(await svc.DeleteAsync(libro.Id));
        Assert.Null(await svc.GetAsync(libro.Id));
        var fila = await db.Libros.IgnoreQueryFilters().SingleAsync();
        Assert.Equal(EstadoRegistro.Eliminado, fila.Estado);
        Assert.NotNull(fila.EliminadoEn);
        Assert.Single(await svc.ListDeletedAsync());
    }

    [Fact]
    public async Task DeleteMany_AplicaCadaPasoSegunElEstadoDeCadaLibro()
    {
        var (_, svc, autorId) = Setup();
        var a = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));
        var b = await svc.CreateAsync(Input("Libro B", "2222222222222", autorId));
        await svc.DeleteAsync(b.Id);

        var resumen = await svc.DeleteManyAsync(new[] { a.Id, b.Id, 9999 });

        Assert.Equal(1, resumen.Inactivados);
        Assert.Equal(1, resumen.Eliminados);
        Assert.Equal(1, resumen.NoEncontrados);
        Assert.Equal(EstadoRegistro.Inactivo, (await svc.GetAsync(a.Id))!.Estado);
        Assert.Null(await svc.GetAsync(b.Id));
    }

    [Fact]
    public async Task Isbn_SePuedeReutilizarTrasBorradoLogico()
    {
        var (_, svc, autorId) = Setup();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));
        await EnviarAPapeleraAsync(svc, libro.Id);

        var errores = await svc.ValidateBusinessRulesAsync(Input("Libro B", "1111111111111", autorId), null);

        Assert.DoesNotContain(nameof(LibroInput.Isbn), errores.Keys);
    }

    [Fact]
    public async Task Isbn_NoSePuedeReutilizarMientrasElLibroEsteInactivo()
    {
        var (_, svc, autorId) = Setup();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));
        await svc.DeleteAsync(libro.Id); // Inactivo

        var errores = await svc.ValidateBusinessRulesAsync(Input("Libro B", "1111111111111", autorId), null);

        Assert.Contains(nameof(LibroInput.Isbn), errores.Keys);
    }

    [Fact]
    public async Task Restore_DevuelveElLibroAlCatalogoComoActivo()
    {
        var (_, svc, autorId) = Setup();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));
        await EnviarAPapeleraAsync(svc, libro.Id);
        Assert.Single(await svc.ListDeletedAsync());

        Assert.Equal(RestoreResult.Ok, await svc.RestoreAsync(libro.Id));

        Assert.Equal(EstadoRegistro.Activo, (await svc.GetAsync(libro.Id))!.Estado);
        Assert.Empty(await svc.ListDeletedAsync());
    }

    [Fact]
    public async Task Restore_FallaSiElIsbnYaLoUsaOtroLibroActivo()
    {
        var (_, svc, autorId) = Setup();
        var viejo = await svc.CreateAsync(Input("Libro viejo", "1111111111111", autorId));
        await EnviarAPapeleraAsync(svc, viejo.Id);
        await svc.CreateAsync(Input("Libro nuevo", "1111111111111", autorId));

        Assert.Equal(RestoreResult.IsbnDuplicado, await svc.RestoreAsync(viejo.Id));
    }

    [Fact]
    public async Task Restore_FallaSiElAutorSigueEliminado()
    {
        var (db, svc, autorId) = Setup();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));
        await EnviarAPapeleraAsync(svc, libro.Id);

        db.Entry(libro).State = EntityState.Detached;
        db.Autores.Remove(await db.Autores.SingleAsync(a => a.Id == autorId));
        await db.SaveChangesAsync();

        Assert.Equal(RestoreResult.AutorEliminado, await svc.RestoreAsync(libro.Id));
        Assert.Equal(RestoreResult.NoEncontrado, await svc.RestoreAsync(9999));
    }

    [Fact]
    public async Task Restore_FallaSiElAutorEstaInactivo()
    {
        var (db, svc, autorId) = Setup();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));
        await EnviarAPapeleraAsync(svc, libro.Id);

        (await db.Autores.SingleAsync()).Estado = EstadoRegistro.Inactivo;
        await db.SaveChangesAsync();

        Assert.Equal(RestoreResult.AutorInactivo, await svc.RestoreAsync(libro.Id));
    }
}