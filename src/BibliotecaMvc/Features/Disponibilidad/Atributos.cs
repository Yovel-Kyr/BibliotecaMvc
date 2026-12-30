using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace BibliotecaMvc.Features.Disponibilidad;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class ModuloDisponibilidadAttribute : Attribute
{
    public ModuloDisponibilidadAttribute(string clave) => Clave = clave.ToLowerInvariant();

    public string Clave { get; }
    public string? Nombre { get; init; }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class SinRestriccionHorariaAttribute : Attribute { }

public sealed class ControlDisponibilidadAttribute : ActionFilterAttribute
{
    public const int OrdenFiltro = -3000;

    public ControlDisponibilidadAttribute() => Order = OrdenFiltro;

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var http = context.HttpContext;
        var clave = ClaveDe(context);

        if (clave is null)
        {
            await next();
            return;
        }

        var bloqueo = await http.RequestServices.GetRequiredService<IDisponibilidadService>()
            .ObtenerBloqueoAsync(clave, http.RequestAborted);

        if (bloqueo is null)
        {
            await next();
            return;
        }

        http.Response.Headers.CacheControl = "no-store";
        context.Result = QuiereHtml(http.Request) ? Html(context, bloqueo) : Json(http, bloqueo);
    }

    private static string? ClaveDe(ActionExecutingContext context)
    {
        if (context.ActionDescriptor is ControllerActionDescriptor accion
            && accion.ControllerName.StartsWith("Disponibilidad", StringComparison.OrdinalIgnoreCase))
            return null;

        var endpoint = context.HttpContext.GetEndpoint();
        var clave = endpoint is null ? null : RegistroModulos.ClaveDe(endpoint.Metadata);

        return clave is null || clave.StartsWith("disponibilidad", StringComparison.OrdinalIgnoreCase) ? null : clave;
    }

    private static bool QuiereHtml(HttpRequest r) =>
        !r.Path.StartsWithSegments("/api")
        && r.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase);

    private static IActionResult Json(HttpContext http, BloqueoHorario b)
    {
        var problema = new ProblemDetails
        {
            Title = "Módulo fuera de horario.",
            Status = StatusCodes.Status423Locked,
            Detail = b.Mensaje,
            Instance = http.Request.Path,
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

        return new JsonResult(problema)
        {
            StatusCode = StatusCodes.Status423Locked,
            ContentType = "application/problem+json"
        };
    }

    private static IActionResult Html(ActionExecutingContext context, BloqueoHorario b)
    {
        var servicios = context.HttpContext.RequestServices;
        return new ViewResult
        {
            ViewName = "~/Features/Shared/Views/FueraDeHorario.cshtml",
            StatusCode = StatusCodes.Status423Locked,
            ViewData = new ViewDataDictionary<BloqueoHorario>(
                servicios.GetRequiredService<IModelMetadataProvider>(), new ModelStateDictionary()) { Model = b },
            TempData = servicios.GetRequiredService<ITempDataDictionaryFactory>().GetTempData(context.HttpContext)
        };
    }
}