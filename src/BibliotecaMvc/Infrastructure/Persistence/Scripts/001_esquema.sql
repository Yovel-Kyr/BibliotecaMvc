-- Esquema idempotente: se puede ejecutar en cada arranque, sobre una base vacía o existente.

/* ===== ASP.NET Core Identity ===== */
IF OBJECT_ID(N'dbo.AspNetRoles', N'U') IS NULL
    CREATE TABLE dbo.AspNetRoles (
        Id nvarchar(450) NOT NULL CONSTRAINT PK_AspNetRoles PRIMARY KEY,
        Name nvarchar(256) NULL,
        NormalizedName nvarchar(256) NULL,
        ConcurrencyStamp nvarchar(max) NULL);

IF OBJECT_ID(N'dbo.AspNetUsers', N'U') IS NULL
    CREATE TABLE dbo.AspNetUsers (
        Id nvarchar(450) NOT NULL CONSTRAINT PK_AspNetUsers PRIMARY KEY,
        NombreCompleto nvarchar(100) NULL,
        AcercaDe nvarchar(500) NULL,
        FechaRegistroUtc datetime2 NULL,
        AvatarPreset nvarchar(20) NULL,
        AvatarMimeType nvarchar(30) NULL,
        AvatarBytes varbinary(max) NULL,
        UserName nvarchar(256) NULL,
        NormalizedUserName nvarchar(256) NULL,
        Email nvarchar(256) NULL,
        NormalizedEmail nvarchar(256) NULL,
        EmailConfirmed bit NOT NULL,
        PasswordHash nvarchar(max) NULL,
        SecurityStamp nvarchar(max) NULL,
        ConcurrencyStamp nvarchar(max) NULL,
        PhoneNumber nvarchar(max) NULL,
        PhoneNumberConfirmed bit NOT NULL,
        TwoFactorEnabled bit NOT NULL,
        LockoutEnd datetimeoffset NULL,
        LockoutEnabled bit NOT NULL,
        AccessFailedCount int NOT NULL);

IF OBJECT_ID(N'dbo.AspNetRoleClaims', N'U') IS NULL
    CREATE TABLE dbo.AspNetRoleClaims (
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_AspNetRoleClaims PRIMARY KEY,
        RoleId nvarchar(450) NOT NULL
            CONSTRAINT FK_AspNetRoleClaims_AspNetRoles_RoleId REFERENCES dbo.AspNetRoles(Id) ON DELETE CASCADE,
        ClaimType nvarchar(max) NULL,
        ClaimValue nvarchar(max) NULL);

IF OBJECT_ID(N'dbo.AspNetUserClaims', N'U') IS NULL
    CREATE TABLE dbo.AspNetUserClaims (
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_AspNetUserClaims PRIMARY KEY,
        UserId nvarchar(450) NOT NULL
            CONSTRAINT FK_AspNetUserClaims_AspNetUsers_UserId REFERENCES dbo.AspNetUsers(Id) ON DELETE CASCADE,
        ClaimType nvarchar(max) NULL,
        ClaimValue nvarchar(max) NULL);

IF OBJECT_ID(N'dbo.AspNetUserLogins', N'U') IS NULL
    CREATE TABLE dbo.AspNetUserLogins (
        LoginProvider nvarchar(450) NOT NULL,
        ProviderKey nvarchar(450) NOT NULL,
        ProviderDisplayName nvarchar(max) NULL,
        UserId nvarchar(450) NOT NULL
            CONSTRAINT FK_AspNetUserLogins_AspNetUsers_UserId REFERENCES dbo.AspNetUsers(Id) ON DELETE CASCADE,
        CONSTRAINT PK_AspNetUserLogins PRIMARY KEY (LoginProvider, ProviderKey));

IF OBJECT_ID(N'dbo.AspNetUserRoles', N'U') IS NULL
    CREATE TABLE dbo.AspNetUserRoles (
        UserId nvarchar(450) NOT NULL
            CONSTRAINT FK_AspNetUserRoles_AspNetUsers_UserId REFERENCES dbo.AspNetUsers(Id) ON DELETE CASCADE,
        RoleId nvarchar(450) NOT NULL
            CONSTRAINT FK_AspNetUserRoles_AspNetRoles_RoleId REFERENCES dbo.AspNetRoles(Id) ON DELETE CASCADE,
        CONSTRAINT PK_AspNetUserRoles PRIMARY KEY (UserId, RoleId));

IF OBJECT_ID(N'dbo.AspNetUserTokens', N'U') IS NULL
    CREATE TABLE dbo.AspNetUserTokens (
        UserId nvarchar(450) NOT NULL
            CONSTRAINT FK_AspNetUserTokens_AspNetUsers_UserId REFERENCES dbo.AspNetUsers(Id) ON DELETE CASCADE,
        LoginProvider nvarchar(450) NOT NULL,
        Name nvarchar(450) NOT NULL,
        Value nvarchar(max) NULL,
        CONSTRAINT PK_AspNetUserTokens PRIMARY KEY (UserId, LoginProvider, Name));
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'RoleNameIndex' AND object_id = OBJECT_ID(N'dbo.AspNetRoles'))
    CREATE UNIQUE INDEX RoleNameIndex ON dbo.AspNetRoles (NormalizedName) WHERE NormalizedName IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UserNameIndex' AND object_id = OBJECT_ID(N'dbo.AspNetUsers'))
    CREATE UNIQUE INDEX UserNameIndex ON dbo.AspNetUsers (NormalizedUserName) WHERE NormalizedUserName IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'EmailIndex' AND object_id = OBJECT_ID(N'dbo.AspNetUsers'))
    CREATE INDEX EmailIndex ON dbo.AspNetUsers (NormalizedEmail);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AspNetRoleClaims_RoleId' AND object_id = OBJECT_ID(N'dbo.AspNetRoleClaims'))
    CREATE INDEX IX_AspNetRoleClaims_RoleId ON dbo.AspNetRoleClaims (RoleId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AspNetUserClaims_UserId' AND object_id = OBJECT_ID(N'dbo.AspNetUserClaims'))
    CREATE INDEX IX_AspNetUserClaims_UserId ON dbo.AspNetUserClaims (UserId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AspNetUserLogins_UserId' AND object_id = OBJECT_ID(N'dbo.AspNetUserLogins'))
    CREATE INDEX IX_AspNetUserLogins_UserId ON dbo.AspNetUserLogins (UserId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AspNetUserRoles_RoleId' AND object_id = OBJECT_ID(N'dbo.AspNetUserRoles'))
    CREATE INDEX IX_AspNetUserRoles_RoleId ON dbo.AspNetUserRoles (RoleId);
GO
/* ===== Catálogo ===== */
IF OBJECT_ID(N'dbo.Autores', N'U') IS NULL
    CREATE TABLE dbo.Autores (
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Autores PRIMARY KEY,
        Nombre nvarchar(100) NOT NULL,
        Nacionalidad nvarchar(60) NOT NULL,
        FechaNacimiento date NULL,
        Estado int NOT NULL CONSTRAINT DF_Autores_Estado DEFAULT 0,
        EliminadoEn datetime2 NULL);

IF OBJECT_ID(N'dbo.Libros', N'U') IS NULL
    CREATE TABLE dbo.Libros (
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Libros PRIMARY KEY,
        Titulo nvarchar(150) NOT NULL,
        Isbn nvarchar(13) NOT NULL,
        AnioPublicacion int NOT NULL,
        Precio decimal(10,2) NOT NULL CONSTRAINT CK_Libros_Precio_NoNegativo CHECK (Precio >= 0),
        Stock int NOT NULL CONSTRAINT CK_Libros_Stock_NoNegativo CHECK (Stock >= 0),
        StockMinimo int NOT NULL CONSTRAINT DF_Libros_StockMinimo DEFAULT 10,
        AutorId int NOT NULL CONSTRAINT FK_Libros_Autores_AutorId REFERENCES dbo.Autores(Id),
        Estado int NOT NULL CONSTRAINT DF_Libros_Estado DEFAULT 0,
        EliminadoEn datetime2 NULL);

IF OBJECT_ID(N'dbo.PoliticasInventario', N'U') IS NULL
    CREATE TABLE dbo.PoliticasInventario (
        Id int NOT NULL CONSTRAINT PK_PoliticasInventario PRIMARY KEY,
        StockMinimo int NOT NULL,
        ActualizadoEn datetime2 NOT NULL,
        ActualizadoPor nvarchar(256) NULL);

IF NOT EXISTS (SELECT 1 FROM dbo.PoliticasInventario WHERE Id = 1)
    INSERT INTO dbo.PoliticasInventario (Id, StockMinimo, ActualizadoEn) VALUES (1, 10, SYSUTCDATETIME());

IF OBJECT_ID(N'dbo.ConfiguracionesCatalogo', N'U') IS NULL
    CREATE TABLE dbo.ConfiguracionesCatalogo (
        Id int NOT NULL CONSTRAINT PK_ConfiguracionesCatalogo PRIMARY KEY,
        PrecioMaximoLibro decimal(18,2) NOT NULL
            CONSTRAINT DF_ConfiguracionesCatalogo_PrecioMaximo DEFAULT 10.00
            CONSTRAINT CK_ConfiguracionesCatalogo_PrecioMaximo CHECK (PrecioMaximoLibro > 0),
        ActualizadoEnUtc datetime2 NOT NULL);

IF OBJECT_ID(N'dbo.DisponibilidadApis', N'U') IS NULL
    CREATE TABLE dbo.DisponibilidadApis (
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_DisponibilidadApis PRIMARY KEY,
        Clave nvarchar(50) NOT NULL,
        Nombre nvarchar(100) NOT NULL,
        HoraInicio time NOT NULL,
        HoraFin time NOT NULL,
        RestriccionActiva bit NOT NULL,
        ActualizadoEn datetime2 NULL,
        ActualizadoPor nvarchar(256) NULL);

IF OBJECT_ID(N'dbo.AjustesDisponibilidad', N'U') IS NULL
    CREATE TABLE dbo.AjustesDisponibilidad (
        Id int NOT NULL CONSTRAINT PK_AjustesDisponibilidad PRIMARY KEY,
        ZonaHoraria nvarchar(100) NOT NULL,
        ActualizadoEn datetime2 NULL,
        ActualizadoPor nvarchar(256) NULL);
GO
/* ===== Migración de bases creadas por versiones anteriores ===== */
IF COL_LENGTH(N'dbo.Autores', N'Eliminado') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.Autores', N'Estado') IS NULL
        EXEC(N'ALTER TABLE dbo.Autores ADD Estado int NOT NULL CONSTRAINT DF_Autores_Estado DEFAULT 0');

    EXEC(N'UPDATE dbo.Autores SET Estado = 2 WHERE Eliminado = 1');

    DECLARE @dfAutores sysname = (
        SELECT dc.name FROM sys.default_constraints dc
        JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
        WHERE dc.parent_object_id = OBJECT_ID(N'dbo.Autores') AND c.name = N'Eliminado');
    IF @dfAutores IS NOT NULL
        EXEC(N'ALTER TABLE dbo.Autores DROP CONSTRAINT [' + @dfAutores + N']');

    EXEC(N'ALTER TABLE dbo.Autores DROP COLUMN Eliminado');
END
GO
IF COL_LENGTH(N'dbo.Libros', N'Eliminado') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Libros_Isbn' AND object_id = OBJECT_ID(N'dbo.Libros'))
        DROP INDEX IX_Libros_Isbn ON dbo.Libros;
    IF COL_LENGTH(N'dbo.Libros', N'Estado') IS NULL
        EXEC(N'ALTER TABLE dbo.Libros ADD Estado int NOT NULL CONSTRAINT DF_Libros_Estado DEFAULT 0');

    EXEC(N'UPDATE dbo.Libros SET Estado = 2 WHERE Eliminado = 1');

    DECLARE @dfLibros sysname = (
        SELECT dc.name FROM sys.default_constraints dc
        JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
        WHERE dc.parent_object_id = OBJECT_ID(N'dbo.Libros') AND c.name = N'Eliminado');
    IF @dfLibros IS NOT NULL
        EXEC(N'ALTER TABLE dbo.Libros DROP CONSTRAINT [' + @dfLibros + N']');

    EXEC(N'ALTER TABLE dbo.Libros DROP COLUMN Eliminado');
END
GO
IF COL_LENGTH(N'dbo.Libros', N'StockMinimo') IS NULL
BEGIN
    DECLARE @min int = ISNULL((SELECT StockMinimo FROM dbo.PoliticasInventario WHERE Id = 1), 10);
    DECLARE @sql nvarchar(max) =
        N'ALTER TABLE dbo.Libros ADD StockMinimo int NOT NULL CONSTRAINT DF_Libros_StockMinimo DEFAULT '
        + CAST(@min AS nvarchar(12));
    EXEC(@sql);
END

IF OBJECT_ID(N'dbo.CK_Libros_Precio_Max10', N'C') IS NOT NULL
    ALTER TABLE dbo.Libros DROP CONSTRAINT CK_Libros_Precio_Max10;

IF OBJECT_ID(N'dbo.CK_Libros_Precio_NoNegativo', N'C') IS NULL
    ALTER TABLE dbo.Libros ADD CONSTRAINT CK_Libros_Precio_NoNegativo CHECK (Precio >= 0);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Libros_Isbn' AND object_id = OBJECT_ID(N'dbo.Libros'))
    CREATE UNIQUE INDEX IX_Libros_Isbn ON dbo.Libros (Isbn) WHERE Estado <> 2;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Libros_AutorId' AND object_id = OBJECT_ID(N'dbo.Libros'))
    CREATE INDEX IX_Libros_AutorId ON dbo.Libros (AutorId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DisponibilidadApis_Clave' AND object_id = OBJECT_ID(N'dbo.DisponibilidadApis'))
    CREATE UNIQUE INDEX IX_DisponibilidadApis_Clave ON dbo.DisponibilidadApis (Clave);
