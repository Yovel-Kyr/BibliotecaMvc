using System.Security.Cryptography;
using System.Text;

namespace BibliotecaMvc.Infrastructure.Security;

public sealed class JwtSettings
{
    public const int MinKeyBytes = 32;
    public const string CookieName = "api_token";

    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "";
    public string Audience { get; set; } = "";
    public int ExpirationMinutes { get; set; } = 60;
    public int RememberMinutes { get; set; } = 480;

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

        if (s.RememberMinutes is < 1 or > 10080)
            s.RememberMinutes = 480;

        return s;
    }

    
    public static CookieSecurePolicy PoliticaSegura(IConfiguration config, IHostEnvironment env) =>
        config.GetValue<bool?>("Cookies:RequireHttps") ?? !env.IsDevelopment()
            ? CookieSecurePolicy.Always
            : CookieSecurePolicy.SameAsRequest;

    
    public static CookieOptions OpcionesCookie(HttpContext http, DateTimeOffset? expira = null)
    {
        var politica = PoliticaSegura(
            http.RequestServices.GetRequiredService<IConfiguration>(),
            http.RequestServices.GetRequiredService<IHostEnvironment>());

        return new CookieOptions
        {
            HttpOnly = true,
            Secure = politica == CookieSecurePolicy.Always || http.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Expires = expira,
            IsEssential = true,
            Path = "/"
        };
    }
}