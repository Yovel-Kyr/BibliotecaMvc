using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace BibliotecaMvc.Disponibilidad;

public record BloqueoHorario(
    string Clave, string Modulo, string HoraActual, string HoraInicio, string HoraFin, string ZonaHoraria)
{
    public string Mensaje =>
        $"{Modulo} está temporalmente no disponible. Horario de atención: {HoraInicio} a {HoraFin}.";
}

public class DisponibilidadMiddleware
{
    private readonly RequestDelegate _next;

    public DisponibilidadMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext ctx, IDisponibilidadService servicio, IModelMetadataProvider metadata)
    {
        var endpoint = ctx.GetEndpoint();
        var clave = endpoint is null ? null : RegistroModulos.ClaveDe(endpoint.Metadata);

        if (clave is null || clave.StartsWith("disponibilidad"))
        {
            await _next(ctx);
            return;
        }

        var estado = await servicio.EvaluarAsync(clave, ctx.RequestAborted);
        if (estado is null || estado.Disponible)
        {
            await _next(ctx);
            return;
        }

        var bloqueo = new BloqueoHorario(clave, estado.Config.Nombre, Hora(estado.HoraActual),
            Hora(estado.Config.HoraInicio), Hora(estado.Config.HoraFin), estado.ZonaHoraria);

        ctx.Response.Headers.CacheControl = "no-store";

        if (QuiereHtml(ctx.Request))
            await EscribirHtmlAsync(ctx, bloqueo, metadata);
        else
            await EscribirJsonAsync(ctx, bloqueo);
    }

    private static string Hora(TimeOnly t) => t.ToString("HH:mm", CultureInfo.InvariantCulture);

    private static bool QuiereHtml(HttpRequest r) =>
        !r.Path.StartsWithSegments("/api")
        && r.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase);

    private static Task EscribirJsonAsync(HttpContext ctx, BloqueoHorario b)
    {
        var problema = new ProblemDetails
        {
            Title = "Módulo fuera de horario.",
            Status = StatusCodes.Status423Locked,
            Detail = b.Mensaje,
            Instance = ctx.Request.Path,
            Extensions =
            {
                ["codigo"] = "FUERA_DE_HORARIO",
                ["clave"] = b.Clave,
                ["modulo"] = b.Modulo,
                ["horaActual"] = b.HoraActual,
                ["horaInicio"] = b.HoraInicio,
                ["horaFin"] = b.HoraFin,
                ["zonaHoraria"] = b.ZonaHoraria,
                ["mensaje"] = b.Mensaje
            }
        };
        ctx.Response.StatusCode = StatusCodes.Status423Locked;
        return ctx.Response.WriteAsJsonAsync(problema, options: null, contentType: "application/problem+json");
    }

    private static Task EscribirHtmlAsync(HttpContext ctx, BloqueoHorario b, IModelMetadataProvider metadata)
    {
        var vista = new ViewResult
        {
            ViewName = "~/Views/Shared/FueraDeHorario.cshtml",
            StatusCode = StatusCodes.Status423Locked,
            ViewData = new ViewDataDictionary<BloqueoHorario>(metadata, new ModelStateDictionary()) { Model = b }
        };
        return vista.ExecuteResultAsync(new ActionContext(ctx, ctx.GetRouteData(), new ActionDescriptor()));
    }
}
