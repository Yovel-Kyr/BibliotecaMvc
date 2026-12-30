using Microsoft.AspNetCore.Mvc;

namespace BibliotecaMvc.Features.Shared;

// Petición fetch
public static class RespuestasModal
{
    public static bool EsModal(this HttpRequest r) => r.Headers[SecurityConstants.CabeceraFetch] == "fetch";

    
    public static IActionResult Formulario(this Controller c, string parcial, object modelo)
    {
        if (!c.Request.EsModal()) return c.View(modelo);
        var resultado = c.PartialView(parcial, modelo);
        if (HttpMethods.IsPost(c.Request.Method)) resultado.StatusCode = StatusCodes.Status400BadRequest;
        return resultado;
    }

    
    public static IActionResult Guardado(this Controller c, IActionResult pagina) =>
        c.Request.EsModal() ? c.Ok(new { ok = true }) : pagina;
}
