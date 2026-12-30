# ---------- Etapa 1: compilar y publicar ----------
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copiar solo los .csproj primero: aprovecha la caché de capas en `dotnet restore`
COPY BibliotecaMvc.sln ./
COPY src/BibliotecaMvc/BibliotecaMvc.csproj src/BibliotecaMvc/
COPY tests/BibliotecaMvc.Tests/BibliotecaMvc.Tests.csproj tests/BibliotecaMvc.Tests/
RUN dotnet restore

COPY . .
RUN dotnet publish src/BibliotecaMvc/BibliotecaMvc.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- Etapa 2: imagen final (solo runtime, usuario no root) ----------
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_EnableDiagnostics=0
EXPOSE 8080
COPY --from=build /app/publish .
USER app
ENTRYPOINT ["dotnet", "BibliotecaMvc.dll"]
