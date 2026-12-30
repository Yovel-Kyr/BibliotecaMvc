namespace BibliotecaMvc.Features.Perfil;

public static class AvatarImagen
{
    public const int TamanoMaximoBytes = 1024 * 1024;

    public static async Task<(byte[]? Bytes, string? Mime, string? Error)> LeerAsync(IFormFile archivo, CancellationToken ct)
    {
        if (archivo.Length == 0) return (null, null, "El archivo está vacío.");
        if (archivo.Length > TamanoMaximoBytes) return (null, null, "La imagen no puede superar 1 MB.");

        using var memoria = new MemoryStream();
        await archivo.CopyToAsync(memoria, ct);
        var bytes = memoria.ToArray();

        var mime = DetectarMime(bytes);
        if (mime is null || !string.Equals(mime, archivo.ContentType, StringComparison.OrdinalIgnoreCase))
            return (null, null, "Solo se admiten imágenes JPG, PNG o WEBP válidas.");

        return (bytes, mime, null);
    }

    public static string? DetectarMime(ReadOnlySpan<byte> b)
    {
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF)
            return "image/jpeg";

        if (b.Length >= 8 && b[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            return "image/png";

        if (b.Length >= 12 && b[..4].SequenceEqual("RIFF"u8) && b.Slice(8, 4).SequenceEqual("WEBP"u8))
            return "image/webp";

        return null;
    }
}