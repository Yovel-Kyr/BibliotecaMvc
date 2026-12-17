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

dotnet tool install --global dotnet-ef --version 8.*
dotnet ef migrations add InitialCreate
dotnet ef database update

dotnet run --launch-profile http
dotnet test ../../BibliotecaMvc.sln

---

## 2. Ejecutar todo en Docker

```bash
cp .env.example .env  
docker compose up --build

```
