using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// ---- Configuración
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException(
        "Define ConnectionStrings:DefaultConnection (dotnet user-secrets o variable ConnectionStrings__DefaultConnection).");

// ---- Servicios ----
// EF Core queda solo para Identity; el resto usa SqlDb (ADO.NET).
builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseSqlServer(connectionString));
builder.Services.AddSingleton(new SqlDb(connectionString));
builder.Services.AddScoped<PerfilRepositorio>();

// Identity solo como almacén de usuarios/roles: no registra ningún esquema de autenticación.
builder.Services
    .AddIdentityCore<ApplicationUser>(o =>
    {
        o.Password.RequiredLength = 8;
        o.User.RequireUniqueEmail = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        o.ClaimsIdentity.UserIdClaimType = "sub";
        o.ClaimsIdentity.UserNameClaimType = "name";
        o.ClaimsIdentity.RoleClaimType = "role";
        o.ClaimsIdentity.EmailClaimType = "email";
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddErrorDescriber<SpanishIdentityErrorDescriber>();

var cookieSegura = JwtSettings.PoliticaSegura(builder.Configuration, builder.Environment);

builder.Services.AddAntiforgery(o =>
{
    o.Cookie.HttpOnly = true;
    o.Cookie.SecurePolicy = cookieSegura;
});

builder.Services.Configure<CookieTempDataProviderOptions>(o =>
{
    o.Cookie.HttpOnly = true;
    o.Cookie.SecurePolicy = cookieSegura;
});

builder.Services.AddJwtSecurity(builder.Configuration);

builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<IAutorService, AutorService>();
builder.Services.AddScoped<ILibroService, LibroService>();
builder.Services.AddScoped<StockMinimoService>();
builder.Services.AddScoped<IConfiguracionCatalogoService, ConfiguracionCatalogoService>();

// ---- Disponibilidad horaria ----
var zonaHoraria = TimeZoneInfo.FindSystemTimeZoneById(
    builder.Configuration["Disponibilidad:ZonaHoraria"] ?? "America/Guayaquil");
builder.Services.AddMemoryCache();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<RegistroModulos>();
builder.Services.AddSingleton<IDisponibilidadService>(sp => ActivatorUtilities.CreateInstance<DisponibilidadService>(sp, zonaHoraria));

builder.Services.Configure<RazorViewEngineOptions>(o =>
{
    o.ViewLocationFormats.Clear();
    o.ViewLocationFormats.Add("/Features/{1}/Views/{0}.cshtml");
    o.ViewLocationFormats.Add("/Features/Shared/Views/{0}.cshtml");
});

builder.Services.AddControllersWithViews(o =>
    {
        o.Filters.Add(new ControlDisponibilidadAttribute());

        var m = o.ModelBindingMessageProvider;
        m.SetValueMustNotBeNullAccessor(_ => "Este campo es obligatorio.");
        m.SetMissingBindRequiredValueAccessor(f => $"Falta el valor de {f}.");
        m.SetMissingKeyOrValueAccessor(() => "Se requiere un valor.");
        m.SetMissingRequestBodyRequiredValueAccessor(() => "Se requiere un cuerpo en la solicitud.");
        m.SetValueIsInvalidAccessor(v => $"El valor «{v}» no es válido.");
        m.SetAttemptedValueIsInvalidAccessor((v, f) => $"El valor «{v}» no es válido para {f}.");
        m.SetUnknownValueIsInvalidAccessor(f => $"El valor proporcionado no es válido para {f}.");
        m.SetNonPropertyAttemptedValueIsInvalidAccessor(v => $"El valor «{v}» no es válido.");
        m.SetNonPropertyUnknownValueIsInvalidAccessor(() => "El valor proporcionado no es válido.");
        m.SetValueMustBeANumberAccessor(f => $"{f} debe ser un número válido (use punto como separador decimal).");
        m.SetNonPropertyValueMustBeANumberAccessor(() => "El campo debe ser un número válido.");
    })
    .ConfigureApiBehaviorOptions(o =>
    {
        o.InvalidModelStateResponseFactory = ctx =>
        {
            var pd = new ValidationProblemDetails(ctx.ModelState)
            {
                Title = "Uno o más campos no son válidos.",
                Status = StatusCodes.Status400BadRequest,
                Instance = ctx.HttpContext.Request.Path
            };
            return new BadRequestObjectResult(pd) { ContentTypes = { "application/problem+json" } };
        };
    });

// ---- Límite de intentos del login ----
var intentosPorMinuto = Math.Max(1, builder.Configuration.GetValue("RateLimiting:LoginPorMinuto", 5));
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.OnRejected = async (ctx, ct) =>
    {
        ctx.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger("Auditoria.Autenticacion")
            .LogWarning("Límite de intentos superado en {Ruta}. IP {Ip}.",
                ctx.HttpContext.Request.Path, ctx.HttpContext.Connection.RemoteIpAddress);

        await ctx.HttpContext.Response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Title = "Demasiados intentos. Espera un minuto.",
                Status = StatusCodes.Status429TooManyRequests
            },
            options: null, contentType: "application/problem+json", cancellationToken: ct);
    };
    o.AddPolicy(SecurityConstants.PoliticaLogin, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = intentosPorMinuto,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
});

// ---- Swagger ----
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Biblioteca API",
        Version = "v1",
        Description = "Autenticación JWT: haz POST /api/auth/login, copia el accessToken y pégalo en el botón Authorize."
    });

    o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Pega solo el token (Swagger agrega el prefijo \"Bearer \")."
    });
    o.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme
        {
            Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
        }] = Array.Empty<string>()
    });

    o.DocInclusionPredicate((_, api) => api.RelativePath?.StartsWith("api/", StringComparison.OrdinalIgnoreCase) == true);
});

builder.Services.AddHealthChecks()
    .AddDbContextCheck<ApplicationDbContext>("sqlserver");

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();

// ---- Pipeline HTTP ----
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

if (app.Configuration.GetValue("UseHttpsRedirection", true))
    app.UseHttpsRedirection();

app.UseStaticFiles();

app.UseWhen(ctx => !ctx.Request.Path.StartsWithSegments("/api"),
    branch => branch.UseStatusCodePagesWithReExecute("/Home/Status", "?code={0}"));

app.UseRequestLocalization(new RequestLocalizationOptions()
    .SetDefaultCulture("en-US")
    .AddSupportedCultures("en-US")
    .AddSupportedUICultures("en-US"));

app.UseRouting();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    if (!app.Environment.IsDevelopment() && app.Configuration.GetValue("Swagger:RequireAdmin", true))
    {
        app.UseWhen(ctx => ctx.Request.Path.StartsWithSegments("/swagger"), rama => rama.Use(async (ctx, next) =>
        {
            if (ctx.User.Identity?.IsAuthenticated != true) await ctx.ChallengeAsync();
            else if (!ctx.User.IsInRole("Admin")) await ctx.ForbidAsync();
            else await next(ctx);
        }));
    }

    app.UseSwagger();
    app.UseSwaggerUI(o =>
    {
        o.SwaggerEndpoint("/swagger/v1/swagger.json", "Biblioteca API v1");
        o.RoutePrefix = "swagger";
    });
}

app.MapHealthChecks("/health");
app.MapHealthChecks("/health/live", new() { Predicate = _ => false });

app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapControllers();
app.MapGet("/cuenta", () => Results.Redirect("/cuenta/login")).ExcludeFromDescription();

using (var scope = app.Services.CreateScope())
{
    await InicializadorBaseDatos.AplicarAsync(connectionString, app.Logger);
    await DbSeeder.SeedAsync(scope.ServiceProvider, app.Configuration, connectionString, app.Logger);
    await DisponibilidadInicializador.InicializarAsync(scope.ServiceProvider);
}

app.Run();