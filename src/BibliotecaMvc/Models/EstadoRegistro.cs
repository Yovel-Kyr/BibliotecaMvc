using System.Text.Json.Serialization;

namespace BibliotecaMvc.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum EstadoRegistro
{
    Activo = 0,
    Inactivo = 1,
    Eliminado = 2
}

public static class EstadoRegistroExtensions
{
    public static string BadgeCss(this EstadoRegistro estado) => estado switch
    {
        EstadoRegistro.Activo => "badge badge-estado-activo",
        EstadoRegistro.Inactivo => "badge text-bg-secondary",
        _ => "badge badge-estado-eliminado"
    };

    /// <summary>Solo Activo e Inactivo se pueden elegir al editar.</summary>
    public static bool EsEditable(this EstadoRegistro estado) =>
        estado is EstadoRegistro.Activo or EstadoRegistro.Inactivo;
}