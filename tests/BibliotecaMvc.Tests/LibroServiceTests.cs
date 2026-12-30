using BibliotecaMvc.Domain;
using BibliotecaMvc.Features.Autores;
using BibliotecaMvc.Features.Libros;
using BibliotecaMvc.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Xunit;

namespace BibliotecaMvc.Tests;

public class LibroServiceTests : IAsyncLifetime
{
    private string _cadena = "";

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        if (_cadena.Length == 0) return;
        SqlConnection.ClearAllPools();
        var b = new SqlConnectionStringBuilder(_cadena);
        var nombre = b.InitialCatalog; // generado por la prueba: solo letras y dígitos
        b.InitialCatalog = "master";
        await new SqlDb(b.ConnectionString).EjecutarAsync(
            $"ALTER DATABASE [{nombre}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{nombre}];");
    }

    // Cada prueba crea su propia base desechable con los mismos scripts de la aplicación.
    private async Task<(SqlDb Db, LibroService Svc, int AutorId)> SetupAsync()
    {
        var b = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable(SqlFactAttribute.Variable))
        {
            InitialCatalog = "test" + Guid.NewGuid().ToString("N")
        };
        _cadena = b.ConnectionString;
        await InicializadorBaseDatos.AplicarAsync(_cadena);

        var db = new SqlDb(_cadena);
        var autor = new Autor { Nombre = "Autor de prueba", Nacionalidad = "Ecuador", FechaNacimiento = new DateOnly(1950, 1, 1) };
        await new AutorService(db).CrearAsync(autor);
        return (db, new LibroService(db), autor.Id);
    }

    private static Task CambiarEstadoAutorAsync(SqlDb db, int id, EstadoRegistro estado) =>
        db.EjecutarAsync("UPDATE dbo.Autores SET Estado = @estado WHERE Id = @id", default,
            P.Int("@estado", (int)estado), P.Int("@id", id));

    private static LibroInput Input(string titulo, string isbn, int autorId) => new()
    {
        Titulo = titulo, Isbn = isbn, AnioPublicacion = 2000, Precio = 10m, Stock = 1, AutorId = autorId
    };

    private static async Task EnviarAPapeleraAsync(LibroService svc, int id)
    {
        await svc.DeleteAsync(id);
        await svc.DeleteAsync(id);
    }

    [SqlFact]
    public async Task Create_PersisteLibroConSuAutor()
    {
        var (db, svc, autorId) = await SetupAsync();

        var creado = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));
        var leido = await svc.GetAsync(creado.Id);

        Assert.NotNull(leido);
        Assert.Equal("Autor de prueba", leido!.Autor.Nombre);
        Assert.Equal(EstadoRegistro.Activo, leido.Estado);
        Assert.Equal(1, await db.EscalarAsync<int>("SELECT COUNT(*) FROM dbo.Libros"));
    }

    [SqlFact]
    public async Task Validate_DetectaIsbnDuplicadoYAutorInexistente()
    {
        var (_, svc, autorId) = await SetupAsync();
        await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));

        var errores = await svc.ValidateBusinessRulesAsync(Input("Libro B", "1111111111111", 999), null);

        Assert.Contains(nameof(LibroInput.Isbn), errores.Keys);
        Assert.Contains(nameof(LibroInput.AutorId), errores.Keys);
    }

    [SqlFact]
    public async Task Validate_SoloPermiteAutoresActivos_PeroConservaElAutorActualAlEditar()
    {
        var (db, svc, autorId) = await SetupAsync();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));

        await CambiarEstadoAutorAsync(db, autorId, EstadoRegistro.Inactivo);

        var nuevo = await svc.ValidateBusinessRulesAsync(Input("Libro B", "2222222222222", autorId), null);
        Assert.Contains(nameof(LibroInput.AutorId), nuevo.Keys);

        var edicion = await svc.ValidateBusinessRulesAsync(Input("Libro A", "1111111111111", autorId), libro.Id);
        Assert.DoesNotContain(nameof(LibroInput.AutorId), edicion.Keys);
    }

    [SqlFact]
    public async Task Validate_RechazaEstadoEliminadoEnEdicion()
    {
        var (_, svc, autorId) = await SetupAsync();
        var input = Input("Libro A", "1111111111111", autorId);
        input.Estado = EstadoRegistro.Eliminado;

        var errores = await svc.ValidateBusinessRulesAsync(input, null);

        Assert.Contains(nameof(LibroInput.Estado), errores.Keys);
    }

    [SqlFact]
    public async Task Update_PermiteCambiarEntreActivoEInactivo()
    {
        var (_, svc, autorId) = await SetupAsync();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));

        var input = Input("Libro A", "1111111111111", autorId);
        input.Estado = EstadoRegistro.Inactivo;
        Assert.True(await svc.UpdateAsync(libro.Id, input));
        Assert.Equal(EstadoRegistro.Inactivo, (await svc.GetAsync(libro.Id))!.Estado);

        input.Estado = EstadoRegistro.Activo;
        Assert.True(await svc.UpdateAsync(libro.Id, input));
        Assert.Equal(EstadoRegistro.Activo, (await svc.GetAsync(libro.Id))!.Estado);
    }

    [SqlFact]
    public async Task List_FiltraBuscaOrdenaYPagina()
    {
        var (_, svc, autorId) = await SetupAsync();
        for (var i = 1; i <= 7; i++)
            await svc.CreateAsync(Input($"Libro {i}", $"{i:D13}", autorId));

        var busqueda = await svc.ListAsync(new LibroQuery("libro 3", null, null, 1, 5));
        Assert.Single(busqueda.Items);

        var pagina2 = await svc.ListAsync(new LibroQuery(null, null, "titulo_desc", 2, 5));
        Assert.Equal(2, pagina2.Items.Count);
        Assert.Equal(2, pagina2.TotalPages);
        Assert.Equal(7, pagina2.TotalCount);
    }

    [SqlFact]
    public async Task List_SoloActivos_OcultaLosInactivos()
    {
        var (_, svc, autorId) = await SetupAsync();
        var a = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));
        await svc.CreateAsync(Input("Libro B", "2222222222222", autorId));
        await svc.DeleteAsync(a.Id); // Inactivo

        var todos = await svc.ListAsync(new LibroQuery(null, null, null, 1, 10));
        var activos = await svc.ListAsync(new LibroQuery(null, null, null, 1, 10, SoloActivos: true));

        Assert.Equal(2, todos.TotalCount);
        Assert.Equal(1, activos.TotalCount);
    }

    [SqlFact]
    public async Task Delete_DevuelveFalseSiNoExiste()
    {
        var (_, svc, _) = await SetupAsync();
        Assert.False(await svc.DeleteAsync(12345));
    }

    [SqlFact]
    public async Task Delete_EsEnDosPasos_ActivoInactivoEliminado()
    {
        var (db, svc, autorId) = await SetupAsync();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));

        
        Assert.True(await svc.DeleteAsync(libro.Id));
        Assert.Equal(EstadoRegistro.Inactivo, (await svc.GetAsync(libro.Id))!.Estado);
        Assert.Empty(await svc.ListDeletedAsync());

        
        Assert.True(await svc.DeleteAsync(libro.Id));
        Assert.Null(await svc.GetAsync(libro.Id));
        var fila = Assert.Single(await svc.ListDeletedAsync());
        Assert.Equal(EstadoRegistro.Eliminado, fila.Estado);
        Assert.NotNull(fila.EliminadoEn);
        Assert.Single(await svc.ListDeletedAsync());
    }

    [SqlFact]
    public async Task DeleteMany_AplicaCadaPasoSegunElEstadoDeCadaLibro()
    {
        var (_, svc, autorId) = await SetupAsync();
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

    [SqlFact]
    public async Task Isbn_SePuedeReutilizarTrasBorradoLogico()
    {
        var (_, svc, autorId) = await SetupAsync();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));
        await EnviarAPapeleraAsync(svc, libro.Id);

        var errores = await svc.ValidateBusinessRulesAsync(Input("Libro B", "1111111111111", autorId), null);

        Assert.DoesNotContain(nameof(LibroInput.Isbn), errores.Keys);
    }

    [SqlFact]
    public async Task Isbn_NoSePuedeReutilizarMientrasElLibroEsteInactivo()
    {
        var (_, svc, autorId) = await SetupAsync();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));
        await svc.DeleteAsync(libro.Id); // Inactivo

        var errores = await svc.ValidateBusinessRulesAsync(Input("Libro B", "1111111111111", autorId), null);

        Assert.Contains(nameof(LibroInput.Isbn), errores.Keys);
    }

    [SqlFact]
    public async Task Restore_DevuelveElLibroAlCatalogoComoActivo()
    {
        var (_, svc, autorId) = await SetupAsync();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));
        await EnviarAPapeleraAsync(svc, libro.Id);
        Assert.Single(await svc.ListDeletedAsync());

        Assert.Equal(RestoreResult.Ok, await svc.RestoreAsync(libro.Id));

        Assert.Equal(EstadoRegistro.Activo, (await svc.GetAsync(libro.Id))!.Estado);
        Assert.Empty(await svc.ListDeletedAsync());
    }

    [SqlFact]
    public async Task Restore_FallaSiElIsbnYaLoUsaOtroLibroActivo()
    {
        var (_, svc, autorId) = await SetupAsync();
        var viejo = await svc.CreateAsync(Input("Libro viejo", "1111111111111", autorId));
        await EnviarAPapeleraAsync(svc, viejo.Id);
        await svc.CreateAsync(Input("Libro nuevo", "1111111111111", autorId));

        Assert.Equal(RestoreResult.IsbnDuplicado, await svc.RestoreAsync(viejo.Id));
    }

    [SqlFact]
    public async Task Restore_FallaSiElAutorSigueEliminado()
    {
        var (db, svc, autorId) = await SetupAsync();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));
        await EnviarAPapeleraAsync(svc, libro.Id);

        await CambiarEstadoAutorAsync(db, autorId, EstadoRegistro.Eliminado);

        Assert.Equal(RestoreResult.AutorEliminado, await svc.RestoreAsync(libro.Id));
        Assert.Equal(RestoreResult.NoEncontrado, await svc.RestoreAsync(9999));
    }

    [SqlFact]
    public async Task Restore_FallaSiElAutorEstaInactivo()
    {
        var (db, svc, autorId) = await SetupAsync();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));
        await EnviarAPapeleraAsync(svc, libro.Id);

        await CambiarEstadoAutorAsync(db, autorId, EstadoRegistro.Inactivo);

        Assert.Equal(RestoreResult.AutorInactivo, await svc.RestoreAsync(libro.Id));
    }

    [SqlFact]
    public async Task Parametros_UnTextoMaliciosoSeGuardaComoDato()
    {
        var (_, svc, autorId) = await SetupAsync();
        const string titulo = "x'; DROP TABLE dbo.Libros; --";

        var libro = await svc.CreateAsync(Input(titulo, "1111111111111", autorId));

        Assert.Equal(titulo, (await svc.GetAsync(libro.Id))!.Titulo);
        Assert.Single((await svc.ListAsync(new LibroQuery("'; drop", null, null, 1, 5))).Items);
    }

    [SqlFact]
    public async Task EliminarPermanente_SoloBorraLoQueEstaEnPapelera()
    {
        var (db, svc, autorId) = await SetupAsync();
        var libro = await svc.CreateAsync(Input("Libro A", "1111111111111", autorId));
        Assert.False(await svc.EliminarPermanenteAsync(libro.Id));

        await EnviarAPapeleraAsync(svc, libro.Id);

        Assert.True(await svc.EliminarPermanenteAsync(libro.Id));
        Assert.Equal(0, await db.EscalarAsync<int>("SELECT COUNT(*) FROM dbo.Libros"));
    }
}

/// <summary>Se omite si no hay un SQL Server de pruebas configurado.</summary>
public sealed class SqlFactAttribute : FactAttribute
{
    public const string Variable = "BIBLIOTECA_TEST_SQL";

    public SqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variable)))
            Skip = $"Define {Variable} con una cadena de conexión a SQL Server.";
    }
}
