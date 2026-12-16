using BibliotecaMvc.Disponibilidad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BibliotecaMvc.Controllers;

[Authorize(Roles = "Admin")]
[Route("disponibilidad")]
[SinRestriccionHoraria]
public class DisponibilidadController : Controller
{
    [HttpGet("")]
    public IActionResult Index() => View();
}
