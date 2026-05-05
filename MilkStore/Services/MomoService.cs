using Microsoft.AspNetCore.Mvc;

namespace MilkStore.Services
{
    public class MomoService : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
