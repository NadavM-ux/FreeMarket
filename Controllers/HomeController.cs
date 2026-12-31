using System.Diagnostics;
using AiShop.Models;
using AiShop.Services;
using AiShop.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiShop.Controllers;

public class HomeController : Controller
{
    private readonly CatalogService _catalog;
    private readonly RecommendationService _recommendations;

    public HomeController(CatalogService catalog, RecommendationService recommendations)
    {
        _catalog = catalog;
        _recommendations = recommendations;
    }

    // GET /  : the banner, the categories and every product (the same list as the store, without a filter)
    public async Task<IActionResult> Index()
    {
        var vm = await _catalog.ListAsync(new ProductFilter());
        // Database-driven count: changes automatically when admins add / hide / remove products.
        vm.ProductCount = await _catalog.Visible().CountAsync();
        // "Picked for you": only for a customer with orders
        if (User.IsInRole(Role.Customer)) vm.PickedForYou = await _recommendations.ForCustomerAsync(User.GetUserId()!.Value);
        return View(vm);
    }

    /// <summary>Who took the product photos, and which model each one shows.</summary>
    public IActionResult PhotoCredits() => View();

    /// <summary>Friendly pages for HTTP status codes (404, 403, 400...).</summary>
    [Route("Home/Status/{code:int}")]
    public IActionResult Status(int code)
    {
        ViewBag.Code = code;
        ViewBag.Message = code switch
        {
            400 => "The request was not valid",
            403 => "You do not have permission to view this page",
            404 => "The page or product you are looking for does not exist",
            _ => "Something went wrong"
        };
        return View();
    }

    public IActionResult Error()
    {
        ViewBag.RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
        return View();
    }
}
