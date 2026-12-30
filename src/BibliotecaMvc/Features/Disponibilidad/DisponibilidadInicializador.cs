namespace BibliotecaMvc.Features.Disponibilidad;

/// <summary>Registra los módulos descubiertos que aún no existan (las tablas las crea 001_esquema.sql).</summary>
public static class DisponibilidadInicializador
{
    public static async Task InicializarAsync(IServiceProvider sp)
    {
        var db = sp.GetRequiredService<SqlDb>();

        foreach (var m in sp.GetRequiredService<RegistroModulos>().Modulos.Values)
            await db.EjecutarAsync("""
                INSERT INTO dbo.DisponibilidadApis (Clave, Nombre, HoraInicio, HoraFin, RestriccionActiva)
                SELECT @clave, @nombre, '08:00', '18:00', 0
                WHERE NOT EXISTS (SELECT 1 FROM dbo.DisponibilidadApis WITH (UPDLOCK, HOLDLOCK) WHERE Clave = @clave)
                """, default, P.Texto("@clave", m.Clave), P.Texto("@nombre", m.Nombre));
    }
}
