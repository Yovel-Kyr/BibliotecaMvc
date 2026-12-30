using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BibliotecaMvc.Features.Disponibilidad;

[Authorize(Roles = "Admin")]
[ApiController]
[Route("api/disponibilidad")]
[SinRestriccionHoraria]
public class DisponibilidadApiController : ControllerBase
{
    private readonly IDisponibilidadService _service;
    private readonly RegistroModulos _registro;

    public DisponibilidadApiController(IDisponibilidadService service, RegistroModulos registro)
        => (_service, _registro) = (service, registro);

    [Authorize(Roles = "Admin")]
    [HttpGet]
    [ResponseCache(NoStore = true)]
    public async Task<ActionResult<IEnumerable<DisponibilidadDto>>> List(CancellationToken ct) =>
        Ok((await _service.ListarAsync(ct))
            .Where(e => _registro.Modulos.ContainsKey(e.Config.Clave))
            .OrderBy(e => e.Config.Clave.Split('.')[0])
            .ThenBy(e => Array.IndexOf(RegistroModulos.Operaciones, e.Config.Clave.Split('.')[^1]))
            .Select(ToDto));

    [Authorize(Roles = "Admin")]
    [HttpGet("zona")]
    [ResponseCache(NoStore = true)]
    public async Task<ActionResult<object>> Zona(CancellationToken ct)
    {
        var zonas = TimeZoneInfo.GetSystemTimeZones()
            .Select(z => z.HasIanaId ? z.Id
                : TimeZoneInfo.TryConvertWindowsIdToIanaId(z.Id, out var iana) ? iana : z.Id);
        var actual = await _service.ObtenerZonaAsync(ct);
        return Ok(new { zonaHoraria = actual, zonas = zonas.Append(actual).Distinct().Order() });
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("zona")]
    public async Task<IActionResult> UpdateZona(ZonaHorariaInput input, CancellationToken ct)
    {
        if (await _service.ActualizarZonaAsync(input.ZonaHoraria, User.Identity?.Name, ct)) return NoContent();

        ModelState.AddModelError(nameof(input.ZonaHoraria), "El servidor no reconoce esa zona horaria.");
        return ValidationProblem(title: "Uno o más campos no son válidos.", modelStateDictionary: ModelState);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<DisponibilidadDto>> Update(int id, DisponibilidadInput input, CancellationToken ct)
    {
        var inicio = TimeOnly.ParseExact(input.HoraInicio, "HH:mm", CultureInfo.InvariantCulture);
        var fin = TimeOnly.ParseExact(input.HoraFin, "HH:mm", CultureInfo.InvariantCulture);
        var activa = input.RestriccionActiva!.Value;

        if (activa && inicio == fin)
        {
            ModelState.AddModelError(nameof(input.HoraFin),
                "Inicio y fin no pueden ser iguales. Para atender 24 horas, desactiva la restricción.");
            return ValidationProblem(title: "Uno o más campos no son válidos.", modelStateDictionary: ModelState);
        }

        var estado = await _service.ActualizarAsync(id, inicio, fin, activa, User.Identity?.Name, ct);
        return estado is null ? NotFound() : Ok(ToDto(estado));
    }

    private DisponibilidadDto ToDto(EstadoModulo e)
    {
        static string Hora(TimeOnly t) => t.ToString("HH:mm", CultureInfo.InvariantCulture);
        var c = e.Config;
        var rutas = _registro.Modulos.TryGetValue(c.Clave, out var m) ? m.Rutas : Array.Empty<string>();
        return new(c.Id, c.Clave, c.Nombre, rutas, Hora(c.HoraInicio), Hora(c.HoraFin), c.RestriccionActiva,
            e.Disponible, Hora(e.HoraActual), e.ZonaHoraria, c.ActualizadoEn);
    }
}