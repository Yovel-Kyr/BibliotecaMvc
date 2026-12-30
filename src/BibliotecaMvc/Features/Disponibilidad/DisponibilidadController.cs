using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BibliotecaMvc.Features.Disponibilidad;

[Authorize(Roles = "Admin")]
[Route("disponibilidad")]
[SinRestriccionHoraria]
public class DisponibilidadController : Controller
{
    [HttpGet("")]
    public IActionResult Index() => View();
}
