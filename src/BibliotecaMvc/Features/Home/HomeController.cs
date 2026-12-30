using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BibliotecaMvc.Features.Home;

[AllowAnonymous]
[SinRestriccionHoraria]
public class HomeController : Controller
{
    public IActionResult Index() => RedirectToAction("Index", "Libros");

    public IActionResult Error() => View("Status", 500);

    public IActionResult Status(int code) => View(code);
}
