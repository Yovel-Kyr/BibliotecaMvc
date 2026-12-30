using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace BibliotecaMvc.Infrastructure.Security;

public static class JwtAuthenticationExtensions
{
    public static IServiceCollection AddJwtSecurity(this IServiceCollection services, IConfiguration config)
    {
        var jwt = JwtSettings.Load(config);
        services.AddSingleton(jwt);
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddSingleton<ITokenRevocationService, MemoryTokenRevocationService>();
        services.AddScoped<IJwtCookieService, JwtCookieService>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(o =>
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
                        if (string.IsNullOrEmpty(ctx.Request.Headers.Authorization)
                            && CookiePermitida(ctx.Request)
                            && ctx.Request.Cookies.TryGetValue(JwtSettings.CookieName, out var token))
                            ctx.Token = token;
                        return Task.CompletedTask;
                    },
                    OnTokenValidated = async ctx =>
                    {
                        var revocacion = ctx.HttpContext.RequestServices.GetRequiredService<ITokenRevocationService>();
                        var jti = ctx.Principal?.FindFirst("jti")?.Value;
                        if (string.IsNullOrEmpty(jti)
                            || await revocacion.IsRevokedAsync(jti, ctx.HttpContext.RequestAborted))
                            ctx.Fail("Token revocado.");
                    },
                    // En páginas web se redirige; en API y fetch se responde 401/403.
                    OnChallenge = ctx =>
                    {
                        if (!EsNavegacion(ctx.Request)) return Task.CompletedTask;

                        ctx.HandleResponse();
                        var req = ctx.Request;
                        var destino = HttpMethods.IsGet(req.Method)
                            ? "?returnUrl=" + Uri.EscapeDataString(req.PathBase + req.Path + req.QueryString)
                            : "";
                        ctx.Response.Redirect(req.PathBase + "/cuenta/login" + destino);
                        return Task.CompletedTask;
                    },
                    OnForbidden = ctx =>
                    {
                        if (EsNavegacion(ctx.Request))
                            ctx.Response.Redirect(ctx.Request.PathBase + "/cuenta/accessdenied");
                        return Task.CompletedTask;
                    }
                };
            });

        services.AddAuthorization();
        return services;
    }

    // Anti-CSRF: en la API, una escritura autenticada por cookie exige una cabecera
    // que otro origen no puede enviar sin CORS (no está habilitado).
    private static bool CookiePermitida(HttpRequest r) =>
        !r.Path.StartsWithSegments("/api")
        || HttpMethods.IsGet(r.Method)
        || HttpMethods.IsHead(r.Method)
        || r.Headers[SecurityConstants.CabeceraFetch] == "fetch";

    private static bool EsNavegacion(HttpRequest r) =>
        !r.Path.StartsWithSegments("/api") && r.Headers[SecurityConstants.CabeceraFetch] != "fetch";
}
