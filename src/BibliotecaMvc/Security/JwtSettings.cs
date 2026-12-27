using System.Security.Cryptography;
using System.Text;

namespace BibliotecaMvc.Security;

public sealed class JwtSettings
{
    public const int MinKeyBytes = 32;
    public const string CookieName = "api_token";

    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "";
    public string Audience { get; set; } = "";
    public int ExpirationMinutes { get; set; } = 60;

    public static JwtSettings Load(IConfiguration config)
    {
        var s = config.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();

        if (string.IsNullOrWhiteSpace(s.Key) || Encoding.UTF8.GetByteCount(s.Key) < MinKeyBytes)
        {
            var bytes = RandomNumberGenerator.GetBytes(64);
            s.Key = Convert.ToBase64String(bytes);
        }

        if (string.IsNullOrWhiteSpace(s.Issuer))
            s.Issuer = "BibliotecaMvc";
        if (string.IsNullOrWhiteSpace(s.Audience))
            s.Audience = "BibliotecaMvc.Api";
        if (s.ExpirationMinutes is < 1 or > 1440)
            s.ExpirationMinutes = 60;

        return s;
    }

    // Secure obligatorio fuera de desarrollo cuando la app trabaja con HTTPS.
    // Con UseHttpsRedirection=false (docker-compose en HTTP) se ajusta a cada petición,
    // porque el navegador descartaría una cookie Secure recibida por HTTP.
    public static CookieSecurePolicy PoliticaSegura(IConfiguration config, IHostEnvironment env) =>
        !env.IsDevelopment() && config.GetValue("UseHttpsRedirection", true)
            ? CookieSecurePolicy.Always
            : CookieSecurePolicy.SameAsRequest;

    // Mismas opciones al crear y al borrar la cookie del token.
    public static CookieOptions OpcionesCookie(HttpContext http, DateTimeOffset? expira = null)
    {
        var politica = PoliticaSegura(
            http.RequestServices.GetRequiredService<IConfiguration>(),
            http.RequestServices.GetRequiredService<IHostEnvironment>());

        return new CookieOptions
        {
            HttpOnly = true,
            Secure = politica == CookieSecurePolicy.Always || http.Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Expires = expira,
            IsEssential = true,
            Path = "/"
        };
    }
}