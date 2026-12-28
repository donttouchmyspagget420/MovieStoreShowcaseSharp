using Microsoft.AspNetCore.Mvc;

namespace MovieStoreShowcaseSharp.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        return View();
    }
}
