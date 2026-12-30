-- Datos iniciales idempotentes. Los usuarios y roles los crea Identity (DbSeeder).
SET XACT_ABORT ON;

IF NOT EXISTS (SELECT 1 FROM dbo.ConfiguracionesCatalogo WHERE Id = 1)
    INSERT INTO dbo.ConfiguracionesCatalogo (Id, PrecioMaximoLibro, ActualizadoEnUtc)
    VALUES (1, 10.00, SYSUTCDATETIME());

BEGIN TRANSACTION;
IF NOT EXISTS (SELECT 1 FROM dbo.Autores WITH (TABLOCKX, HOLDLOCK))
BEGIN
    DECLARE @garcia int, @icaza int, @allende int;
    INSERT INTO dbo.Autores (Nombre, Nacionalidad, FechaNacimiento) VALUES (N'Gabriel García Márquez', N'Colombia', '19270306');
    SET @garcia = SCOPE_IDENTITY();
    INSERT INTO dbo.Autores (Nombre, Nacionalidad, FechaNacimiento) VALUES (N'Jorge Icaza', N'Ecuador', '19060710');
    SET @icaza = SCOPE_IDENTITY();
    INSERT INTO dbo.Autores (Nombre, Nacionalidad, FechaNacimiento) VALUES (N'Isabel Allende', N'Chile', '19420802');
    SET @allende = SCOPE_IDENTITY();

    INSERT INTO dbo.Libros (Titulo, Isbn, AnioPublicacion, Precio, Stock, AutorId) VALUES
        (N'Cien años de soledad', N'9780000000011', 1967, 18.50, 12, @garcia),
        (N'El amor en los tiempos del cólera', N'9780000000028', 1985, 16.00, 8, @garcia),
        (N'Huasipungo', N'9780000000035', 1934, 12.75, 5, @icaza),
        (N'La casa de los espíritus', N'9780000000042', 1982, 17.25, 10, @allende),
        (N'Eva Luna', N'9780000000059', 1987, 14.90, 7, @allende),
        (N'Crónica de una muerte anunciada', N'9780000000066', 1981, 11.00, 9, @garcia);
END
COMMIT TRANSACTION;
