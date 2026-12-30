using Microsoft.AspNetCore.Mvc;

namespace BibliotecaMvc.Features.Shared;

// Un mismo endpoint sirve la página completa o el contenido del modal (petición fetch).
public static class RespuestasModal
{
    public static bool EsModal(this HttpRequest r) => r.Headers[SecurityConstants.CabeceraFetch] == "fetch";

    // GET: 200 con el formulario. POST con errores: 400 con el formulario y su ModelState.
    public static IActionResult Formulario(this Controller c, string parcial, object modelo)
    {
        if (!c.Request.EsModal()) return c.View(modelo);
        var resultado = c.PartialView(parcial, modelo);
        if (HttpMethods.IsPost(c.Request.Method)) resultado.StatusCode = StatusCodes.Status400BadRequest;
        return resultado;
    }

    // Tras guardar: JSON para el modal (TempData se muestra al recargar) o la redirección de siempre.
    public static IActionResult Guardado(this Controller c, IActionResult pagina) =>
        c.Request.EsModal() ? c.Ok(new { ok = true }) : pagina;
}
