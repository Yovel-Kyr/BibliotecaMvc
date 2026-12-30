namespace BibliotecaMvc.Features.Perfil;

/// <summary>
/// Datos de perfil sobre AspNetUsers con SQL explícito.
/// Contraseñas, roles, bloqueo y alta de usuarios siguen en ASP.NET Core Identity.
/// </summary>
public class PerfilRepositorio
{
    private readonly SqlDb _db;
    public PerfilRepositorio(SqlDb db) => _db = db;

    public async Task<PerfilDto?> ObtenerAsync(string? id, CancellationToken ct) =>
        (await _db.ConsultarAsync("""
            SELECT Id, Email, NombreCompleto, PhoneNumber, AcercaDe, FechaRegistroUtc, AvatarPreset,
                   CAST(CASE WHEN AvatarMimeType IS NULL THEN 0 ELSE 1 END AS bit)
            FROM dbo.AspNetUsers WHERE Id = @id
            """, r => new PerfilDto(r.GetString(0), r.TextoONull(1) ?? "", r.TextoONull(2), r.TextoONull(3),
                r.TextoONull(4), r.FechaHoraONull(5), r.TextoONull(6), r.GetBoolean(7)),
            ct, P.Texto("@id", id))).FirstOrDefault();

    public async Task<(byte[] Bytes, string Mime)?> ObtenerFotoAsync(string? id, CancellationToken ct)
    {
        var filas = await _db.ConsultarAsync("""
            SELECT AvatarBytes, AvatarMimeType FROM dbo.AspNetUsers
            WHERE Id = @id AND AvatarBytes IS NOT NULL AND AvatarMimeType IS NOT NULL
            """, r => (r.GetFieldValue<byte[]>(0), r.GetString(1)), ct, P.Texto("@id", id));
        return filas.Count == 0 ? null : filas[0];
    }

    /// <summary>false si otra petición modificó el usuario (ConcurrencyStamp distinto).</summary>
    public async Task<bool> GuardarAsync(ApplicationUser user, CancellationToken ct)
    {
        var nuevoSello = Guid.NewGuid().ToString();
        var filas = await _db.EjecutarAsync("""
            UPDATE dbo.AspNetUsers
            SET NombreCompleto = @nombre, PhoneNumber = @telefono, AcercaDe = @acercaDe,
                AvatarPreset = @preset, AvatarBytes = @bytes, AvatarMimeType = @mime,
                ConcurrencyStamp = @nuevoSello
            WHERE Id = @id AND (ConcurrencyStamp = @sello OR (ConcurrencyStamp IS NULL AND @sello IS NULL))
            """, ct,
            P.Texto("@id", user.Id), P.Texto("@nombre", user.NombreCompleto),
            P.Texto("@telefono", user.PhoneNumber), P.Texto("@acercaDe", user.AcercaDe),
            P.Texto("@preset", user.AvatarPreset), P.Binario("@bytes", user.AvatarBytes),
            P.Texto("@mime", user.AvatarMimeType), P.Texto("@sello", user.ConcurrencyStamp),
            P.Texto("@nuevoSello", nuevoSello));

        if (filas > 0) user.ConcurrencyStamp = nuevoSello;
        return filas > 0;
    }
}
