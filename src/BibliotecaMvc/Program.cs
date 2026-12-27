using System.Globalization;
using System.Text;
using System.Threading.RateLimiting;
using BibliotecaMvc.Data;
using BibliotecaMvc.Disponibilidad;
using BibliotecaMvc.Localization;
using BibliotecaMvc.Models;
using BibliotecaMvc.Security;
using BibliotecaMvc.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// ---- Configuración
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException(
        "Define ConnectionStrings:DefaultConnection (dotnet user-secrets o variable ConnectionStrings__DefaultConnection).");

// ---- Servicios ----
builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseSqlServer(connectionString));

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(o =>
    {
        o.Password.RequiredLength = 8;
        o.User.RequireUniqueEmail = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddErrorDescriber<SpanishIdentityErrorDescriber>()
    .AddDefaultTokenProviders();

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

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Account/Login";
    o.AccessDeniedPath = "/Account/AccessDenied";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.SecurePolicy = cookieSegura;
    o.ExpireTimeSpan = SesionConstantes.DuracionCookie;
    o.SlidingExpiration = true;

    
    var validarSello = o.Events.OnValidatePrincipal;
    o.Events.OnValidatePrincipal = async ctx =>
    {
        var revocacion = ctx.HttpContext.RequestServices.GetRequiredService<ITokenRevocationService>();
        if (!ctx.Properties.Items.TryGetValue(SesionConstantes.Sid, out var sid)
            || string.IsNullOrEmpty(sid)
            || await revocacion.IsRevokedAsync(sid, ctx.HttpContext.RequestAborted))
        {
            ctx.RejectPrincipal();
            return;
        }

        await validarSello(ctx);
    };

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

var jwt = JwtSettings.Load(builder.Configuration);
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton<IJwtTokenService, JwtTokenService>();
builder.Services.AddSingleton<ITokenRevocationService, MemoryTokenRevocationService>();
builder.Services.AddScoped<ISesionWeb, SesionWeb>();


builder.Services.AddAuthentication(o =>
    {
        o.DefaultAuthenticateScheme = SesionConstantes.EsquemaHibrido;
        o.DefaultChallengeScheme = SesionConstantes.EsquemaHibrido;
        o.DefaultForbidScheme = SesionConstantes.EsquemaHibrido;
    })
    .AddPolicyScheme(SesionConstantes.EsquemaHibrido, null, o =>
        o.ForwardDefaultSelector = ctx =>
        {
            if (!ctx.Request.Path.StartsWithSegments("/api")) return IdentityConstants.ApplicationScheme;

            var conBearer = ctx.Request.Headers.Authorization.ToString()
                .StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase);
            var soloToken = ctx.Request.Cookies.ContainsKey(JwtSettings.CookieName)
                && !ctx.Request.Cookies.ContainsKey(".AspNetCore." + IdentityConstants.ApplicationScheme);
            return conBearer || soloToken
                ? JwtBearerDefaults.AuthenticationScheme
                : IdentityConstants.ApplicationScheme;
        })
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ValidateIssuerSigningKey = true,
            RequireSignedTokens = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
            ClockSkew = TimeSpan.Zero,
            NameClaimType = "name",
            RoleClaimType = "role"
        };

        o.Events = new JwtBearerEvents
        {
            OnMessageReceived = ctx =>
            {
                if (string.IsNullOrEmpty(ctx.Request.Headers.Authorization) &&
                    ctx.Request.Cookies.TryGetValue(JwtSettings.CookieName, out var t))
                    ctx.Token = t;
                return Task.CompletedTask;
            },
            OnTokenValidated = async ctx =>
            {
                var revocacion = ctx.HttpContext.RequestServices.GetRequiredService<ITokenRevocationService>();
                var jti = ctx.Principal?.FindFirst("jti")?.Value;
                var sid = ctx.Principal?.FindFirst(SesionConstantes.Sid)?.Value;
                var ct = ctx.HttpContext.RequestAborted;

                if (string.IsNullOrEmpty(jti)
                    || await revocacion.IsRevokedAsync(jti, ct)
                    || (sid is not null && await revocacion.IsRevokedAsync(sid, ct)))
                {
                    ctx.Fail("Token revocado.");
                }
            }
        };
    });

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
    o.AddPolicy(SesionConstantes.PoliticaLogin, http => RateLimitPartition.GetFixedWindowLimiter(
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

builder.Services.AddAuthorization(options =>
{
    
    options.AddPolicy("AdminApiOApp", policy => policy.RequireRole("Admin"));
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
            var sesion = await ctx.AuthenticateAsync(IdentityConstants.ApplicationScheme);
            if (!sesion.Succeeded) await ctx.ChallengeAsync(IdentityConstants.ApplicationScheme);
            else if (!sesion.Principal.IsInRole("Admin")) await ctx.ForbidAsync(IdentityConstants.ApplicationScheme);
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

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await InicializadorBaseDatos.AplicarAsync(db);
    await DbSeeder.SeedAsync(scope.ServiceProvider, app.Configuration, app.Logger);
    await DisponibilidadInicializador.InicializarAsync(scope.ServiceProvider);
}

app.Run();