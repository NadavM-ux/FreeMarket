using AiShop.Data;
using AiShop.Models;
using AiShop.Services;
using AiShop.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiShop.Controllers;

public class ProductsController : Controller
{
    private readonly ShopDbContext _db;
    private readonly CatalogService _catalog;
    private readonly ReviewService _reviews;

    public ProductsController(ShopDbContext db, CatalogService catalog, ReviewService reviews)
    {
        _reviews = reviews;
        _db = db;
        _catalog = catalog;
    }

    // GET /Products?q=...&categoryId=..&minPrice=..&maxPrice=..&inStockOnly=true&onSaleOnly=true&sort=price_asc
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] ProductFilter filter)
    {
        string? filterError = null;

        if (filter.MinPrice is decimal min && filter.MaxPrice is decimal max && min > max)
            ModelState.AddModelError(nameof(filter.MinPrice), "Minimum price cannot be greater than the maximum price.");

        if (!ModelState.IsValid)
        {
            // Invalid filter values are reported and ignored one by one; the valid ones still apply.
            filterError = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).Distinct());
            bool Bad(string key) => ModelState.TryGetValue(key, out var entry) && entry.Errors.Count > 0;
            if (Bad(nameof(filter.MinPrice)) || Bad(nameof(filter.MaxPrice))) filter.MinPrice = filter.MaxPrice = null;
            if (Bad(nameof(filter.CategoryId))) filter.CategoryId = null;
            if (Bad(nameof(filter.Q))) filter.Q = null;
        }

        var vm = await _catalog.ListAsync(filter);
        vm.FilterError = filterError;
        return View(vm);
    }

    // GET /Products/Details/5
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var card = await _catalog.Cards(_catalog.Visible().Where(p => p.Id == id)).FirstOrDefaultAsync();
        if (card == null) return NotFound();   // 404 also for hidden / removed products

        var product = await _db.Products.AsNoTracking().FirstAsync(p => p.Id == id);
        var vm = new ProductDetailsViewModel
        {
            Card = card,
            Description = product.Description,
            Specs = CatalogService.ParseSpecs(product.Specifications),
            Reviews = await _reviews.ForProductAsync(id, User.IsInRole(Role.Customer) ? User.GetUserId() : null),
            Related = await _catalog.Cards(_catalog.Visible().Where(p => p.CategoryId == card.CategoryId && p.Id != id))
                .OrderByDescending(c => c.UnitsSold).Take(4).ToListAsync()
        };
        return View(vm);
    }
}
