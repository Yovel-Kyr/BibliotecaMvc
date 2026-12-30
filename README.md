# 📚 Biblioteca MVC — ASP.NET Core 8

> ⚠️ El código se escribió sin compilarlo en el entorno de generación (sin acceso a NuGet). Ejecuta `dotnet build` y `dotnet test` primero; si algo falla, es un ajuste menor de versión/paquete.

---
## Ejemplo de `.env`

Copia `.env.example` a `.env` y reemplaza los valores por los tuyos:

```env
DB_PASSWORD=TuClaveSql_2024
ADMIN_EMAIL=admin@ejemplo.local
ADMIN_PASSWORD=CambiaEstaClave123!
```

## 1. Ejecutar en local (`dotnet run` + SQL Server en Docker)

```bash
cp .env.example .env
docker compose up -d db

cd src/BibliotecaMvc
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost,1433;Database=biblioteca;User Id=sa;Password=<DB_PASSWORD del .env>;TrustServerCertificate=True"
dotnet user-secrets set "Seed:AdminEmail" "admin@biblioteca.local"
dotnet user-secrets set "Seed:AdminPassword" "Cambia-Esta-Clave-123"

dotnet run --launch-profile http
# pruebas de integración (sin la variable, las de SQL se omiten)
export BIBLIOTECA_TEST_SQL="Server=localhost,1433;User Id=sa;Password=<DB_PASSWORD>;TrustServerCertificate=True"
dotnet test ../../BibliotecaMvc.sln
```

---

## 2. Ejecutar todo en Docker

```bash
cp .env.example .env  
docker compose up --build

```

---
## 3. Arquitectura y autenticación

Vertical Slice (`Features/<Módulo>`), `Domain/` e `Infrastructure/` (Persistence, Security, Identity).

- Único esquema: **JWT Bearer**. Identity se usa solo como almacén de usuarios y roles.
- Web: el JWT viaja en la cookie `HttpOnly` `api_token` (`SameSite=Lax`). API: `Authorization: Bearer`.
- En `/api`, escribir usando la cookie exige `X-Requested-With: fetch` (lo añade `apiFetch`).
- Duración: `Jwt:ExpirationMinutes` (60) o `Jwt:RememberMinutes` (480, "Recordarme"). Sin renovación deslizante.
- La revocación por `jti` vive en `IMemoryCache`: se pierde al reiniciar y no se comparte entre instancias.
- Define `Jwt:Key` (32 bytes o más); si falta, se genera una al arrancar y los tokens dejan de valer al reiniciar.

## 4. Persistencia

No se usan migraciones de EF. Al arrancar, la aplicación crea la base si falta (con reintentos) y ejecuta los scripts idempotentes de `Infrastructure/Persistence/Scripts/`:

| Script | Contenido |
|---|---|
| `001_esquema.sql` | Tablas (incluidas las de Identity), índices y migración de bases anteriores |
| `002_trigger_max_libros.sql` | Máximo 5 libros por autor |
| `003_seed.sql` | Configuración y datos de ejemplo |

| Acceso | Qué cubre |
|---|---|
| SQL explícito (`SqlDb` + `SqlParameter`) | Libros, Autores, Papelera, Disponibilidad, configuración de catálogo, stock mínimo, lectura y edición de Perfil |
| ASP.NET Core Identity (EF Core) | Alta de usuarios, contraseñas, roles, bloqueo y carga del usuario autenticado |
