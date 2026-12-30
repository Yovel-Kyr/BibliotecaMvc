using Microsoft.AspNetCore.Identity;

namespace BibliotecaMvc.Domain;

public class ApplicationUser : IdentityUser
{
    public const int NombreMaximo = 100;
    public const int AcercaDeMaximo = 500;

    [PersonalData]
    public string? NombreCompleto { get; set; }

    [PersonalData]
    public string? AcercaDe { get; set; }

    public DateTime? FechaRegistroUtc { get; set; } = DateTime.UtcNow;

    [PersonalData]
    public string? AvatarPreset { get; set; }

    [PersonalData]
    public string? AvatarMimeType { get; set; }

    [PersonalData]
    public byte[]? AvatarBytes { get; set; }
}