using System.Security.Cryptography;
using System.Text;

namespace BibliotecaMvc.Security;

public enum JwtKeyOrigen { Configurada, Archivo, Efimera }

public sealed class JwtSettings
{
    public const int MinKeyBytes = 32;
    public const string CookieName = "api_token";
    public const string ArchivoClave = "jwt.key";

    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "";
    public string Audience { get; set; } = "";
    public int ExpirationMinutes { get; set; } = 60;

    public JwtKeyOrigen Origen { get; private set; } = JwtKeyOrigen.Configurada;

    public static JwtSettings Load(IConfiguration config, string? directorioClave = null)
    {
        var s = config.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();

        if (string.IsNullOrWhiteSpace(s.Key))
        {
            if (directorioClave is not null && TryCargarOCrearArchivo(directorioClave, out var clave))
            {
                s.Key = clave;
                s.Origen = JwtKeyOrigen.Archivo;
            }
            else
            {
                s.Key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
                s.Origen = JwtKeyOrigen.Efimera;
            }
        }
        else if (Encoding.UTF8.GetByteCount(s.Key) < MinKeyBytes)
            throw new InvalidOperationException($"Jwt:Key es demasiado corta: mínimo {MinKeyBytes} bytes.");

        if (string.IsNullOrWhiteSpace(s.Issuer))
            throw new InvalidOperationException("Falta Jwt:Issuer.");
        if (string.IsNullOrWhiteSpace(s.Audience))
            throw new InvalidOperationException("Falta Jwt:Audience.");
        if (s.ExpirationMinutes is < 1 or > 1440)
            throw new InvalidOperationException("Jwt:ExpirationMinutes debe estar entre 1 y 1440.");

        return s;
    }

    private static bool TryCargarOCrearArchivo(string directorio, out string clave)
    {
        clave = "";
        try
        {
            Directory.CreateDirectory(directorio);
            var ruta = Path.Combine(directorio, ArchivoClave);

            if (File.Exists(ruta) && Leer(ruta, out clave)) return true;

            var nueva = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
            try
            {
                using (var fs = new FileStream(ruta, FileMode.CreateNew, FileAccess.Write))
                    fs.Write(Encoding.UTF8.GetBytes(nueva));
                if (!OperatingSystem.IsWindows())
                    File.SetUnixFileMode(ruta, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                clave = nueva;
                return true;
            }
            catch (IOException)
            {
                return Leer(ruta, out clave);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        static bool Leer(string ruta, out string valor)
        {
            valor = File.ReadAllText(ruta).Trim();
            return Encoding.UTF8.GetByteCount(valor) >= MinKeyBytes;
        }
    }
}