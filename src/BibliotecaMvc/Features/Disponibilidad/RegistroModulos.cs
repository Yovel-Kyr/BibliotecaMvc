using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.Routing;

namespace BibliotecaMvc.Features.Disponibilidad;

public record ModuloRegistrado(string Clave, string Nombre, IReadOnlyList<string> Rutas);

public class RegistroModulos
{
    public static readonly string[] Operaciones = { "ver", "crear", "editar", "eliminar", "restaurar" };

    private readonly Lazy<IReadOnlyDictionary<string, ModuloRegistrado>> _modulos;

    public RegistroModulos(IActionDescriptorCollectionProvider acciones) =>
        _modulos = new(() => Descubrir(acciones));

    public IReadOnlyDictionary<string, ModuloRegistrado> Modulos => _modulos.Value;

    public static string? ClaveDe(IEnumerable<object> metadata)
    {
        var lista = metadata as IReadOnlyCollection<object> ?? metadata.ToList();
        if (lista.OfType<SinRestriccionHorariaAttribute>().Any()) return null;

        var accion = lista.OfType<ControllerActionDescriptor>().LastOrDefault();
        var seccion = lista.OfType<ModuloDisponibilidadAttribute>().LastOrDefault()?.Clave
            ?? accion?.ControllerName.ToLowerInvariant();

        return seccion is null ? null : $"{seccion}.{Operacion(accion?.ActionName ?? "", Metodo(lista))}";
    }

    private static string Operacion(string accion, string metodo)
    {
        if (accion.StartsWith("Create")) return "crear";
        if (accion.StartsWith("Edit") || accion.StartsWith("Update")) return "editar";
        if (accion.StartsWith("Delete")) return "eliminar";
        if (accion.StartsWith("Restore")) return "restaurar";

        return metodo switch { "POST" => "crear", "PUT" or "PATCH" => "editar", "DELETE" => "eliminar", _ => "ver" };
    }

    private static string Metodo(IEnumerable<object> metadata) =>
        metadata.OfType<IActionHttpMethodProvider>().SelectMany(m => m.HttpMethods).LastOrDefault()
        ?? metadata.OfType<HttpMethodMetadata>().SelectMany(m => m.HttpMethods).LastOrDefault()
        ?? "GET";

    private static IReadOnlyDictionary<string, ModuloRegistrado> Descubrir(IActionDescriptorCollectionProvider acciones)
    {
        return acciones.ActionDescriptors.Items
            .OfType<ControllerActionDescriptor>()
            .Select(a => (Accion: a, Clave: ClaveDe(a.EndpointMetadata.Append(a))))
            .Where(x => x.Clave is not null)
            .GroupBy(x => x.Clave!)
            .ToDictionary(g => g.Key, g =>
            {
                var seccion = g.SelectMany(x => x.Accion.EndpointMetadata.OfType<ModuloDisponibilidadAttribute>())
                    .Select(m => m.Nombre).FirstOrDefault(n => n is not null) ?? g.First().Accion.ControllerName;
                var operacion = g.Key[(g.Key.IndexOf('.') + 1)..];

                return new ModuloRegistrado(
                    g.Key,
                    $"{seccion} · {char.ToUpperInvariant(operacion[0])}{operacion[1..]}",
                    g.Select(x => Endpoint(x.Accion)).Distinct().ToList());
            });
    }

    private static string Endpoint(ControllerActionDescriptor a)
    {
        var plantilla = a.AttributeRouteInfo?.Template ?? $"{a.ControllerName}/{a.ActionName}".ToLowerInvariant();
        return $"{Metodo(a.EndpointMetadata)} /{Regex.Replace(plantilla, @":\w+", "")}";
    }
}
