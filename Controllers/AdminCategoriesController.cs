using AiShop.Data;
using AiShop.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiShop.Controllers;

[Authorize(Roles = Role.Admin)]
public class AdminCategoriesController : Controller
{
    private readonly ShopDbContext _db;
    public AdminCategoriesController(ShopDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        ViewBag.Counts = await _db.Categories
            .Select(c => new { c.Id, Count = c.Products.Count(p => !p.IsDeleted) })
            .ToDictionaryAsync(x => x.Id, x => x.Count);
        return View(await _db.Categories.OrderBy(c => c.Name).ToListAsync());
    }

    [HttpGet]
    public IActionResult Create() => View("Form", new Category());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Category model)
    {
        model.Name = model.Name?.Trim() ?? "";
        if (await _db.Categories.AnyAsync(c => c.Name == model.Name))
            ModelState.AddModelError(nameof(model.Name), "A category with this name already exists.");
        if (!ModelState.IsValid) return View("Form", model);

        _db.Categories.Add(new Category { Name = model.Name, Description = model.Description?.Trim() });
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Category \"{model.Name}\" was created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var c = await _db.Categories.FindAsync(id);
        return c == null ? NotFound() : View("Form", c);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Category model)
    {
        var c = await _db.Categories.FindAsync(id);
        if (c == null) return NotFound();
        model.Id = id;
        model.Name = model.Name?.Trim() ?? "";
        if (await _db.Categories.AnyAsync(x => x.Name == model.Name && x.Id != id))
            ModelState.AddModelError(nameof(model.Name), "A category with this name already exists.");
        if (!ModelState.IsValid) return View("Form", model);

        c.Name = model.Name;
        c.Description = model.Description?.Trim();
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Category \"{c.Name}\" was updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var c = await _db.Categories.Include(x => x.Products).FirstOrDefaultAsync(x => x.Id == id);
        if (c == null) return NotFound();
        if (c.Products.Count > 0)
        {
            TempData["Error"] = $"Category \"{c.Name}\" still has {c.Products.Count} product(s) (including removed ones kept for order history) and cannot be deleted.";
            return RedirectToAction(nameof(Index));
        }
        if (await _db.Categories.CountAsync() <= 4)
        {
            TempData["Error"] = "The shop must keep at least four categories.";
            return RedirectToAction(nameof(Index));
        }
        _db.Categories.Remove(c);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Category \"{c.Name}\" was deleted.";
        return RedirectToAction(nameof(Index));
    }
}
