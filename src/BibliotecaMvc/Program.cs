using System.Globalization;
using BibliotecaMvc.Data;
using BibliotecaMvc.Disponibilidad;
using BibliotecaMvc.Services;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using BibliotecaMvc.Localization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ---- Configuración
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException(
        "Define ConnectionStrings:DefaultConnection (dotnet user-secrets o variable ConnectionStrings__DefaultConnection).");

// ---- Servicios ----
builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseNpgsql(connectionString));

builder.Services
    .AddIdentity<IdentityUser, IdentityRole>(o =>
    {
        o.Password.RequiredLength = 8;
        o.User.RequireUniqueEmail = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddErrorDescriber<SpanishIdentityErrorDescriber>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Account/Login";
    o.AccessDeniedPath = "/Account/AccessDenied";
    o.Cookie.HttpOnly = true;                         
    o.Cookie.SameSite = SameSiteMode.Lax;             
    o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; 
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.SlidingExpiration = true;

    
    o.Events.OnRedirectToLogin = ctx =>
    {
        if (ctx.Request.Path.StartsWithSegments("/api")) ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
        else ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
    o.Events.OnRedirectToAccessDenied = ctx =>
    {
        if (ctx.Request.Path.StartsWithSegments("/api")) ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        else ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
});

builder.Services.AddScoped<ILibroService, LibroService>();

// ---- Disponibilidad horaria ----
var zonaHoraria = TimeZoneInfo.FindSystemTimeZoneById(
    builder.Configuration["Disponibilidad:ZonaHoraria"] ?? "America/Guayaquil");
builder.Services.AddMemoryCache();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<RegistroModulos>();
builder.Services.AddSingleton<IDisponibilidadService>(sp => ActivatorUtilities.CreateInstance<DisponibilidadService>(sp, zonaHoraria));

builder.Services.AddControllersWithViews(o =>
    {
        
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

// ---- Swagger ----
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Biblioteca API",
        Version = "v1",
        Description = "API JSON de libros. Autenticación por cookie: inicia sesión en /Account/Login " +
                      "y luego usa \"Try it out\" (el navegador envía la cookie automáticamente)."
    });

    o.DocInclusionPredicate((_, api) => api.RelativePath?.StartsWith("api/", StringComparison.OrdinalIgnoreCase) == true);
});

builder.Services.AddHealthChecks()
    .AddDbContextCheck<ApplicationDbContext>("postgres");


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

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();                       
    app.UseSwaggerUI(o =>
    {
        o.SwaggerEndpoint("/swagger/v1/swagger.json", "Biblioteca API v1");
        o.RoutePrefix = "swagger";          
    });
}

app.UseWhen(ctx => !ctx.Request.Path.StartsWithSegments("/api"),
    branch => branch.UseStatusCodePagesWithReExecute("/Home/Status", "?code={0}"));

app.UseRequestLocalization(new RequestLocalizationOptions()
    .SetDefaultCulture("en-US") 
    .AddSupportedCultures("en-US")
    .AddSupportedUICultures("en-US"));

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<DisponibilidadMiddleware>();

app.MapHealthChecks("/health");                                                   
app.MapHealthChecks("/health/live", new() { Predicate = _ => false });            

app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapControllers(); 

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    if (db.Database.GetMigrations().Any()) await db.Database.MigrateAsync();
    else await db.Database.EnsureCreatedAsync(); 
    await DbSeeder.SeedAsync(scope.ServiceProvider, app.Configuration, app.Logger);
    await DisponibilidadInicializador.InicializarAsync(scope.ServiceProvider);
}

app.Run();