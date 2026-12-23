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
}