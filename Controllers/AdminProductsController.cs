using AiShop.Data;
using AiShop.Models;
using AiShop.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AiShop.Controllers;

[Authorize(Roles = Role.Admin)]
public class AdminProductsController : Controller
{
    private static readonly string[] AllowedImageExtensions = { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
    private const long MaxImageBytes = 2 * 1024 * 1024;

    private readonly ShopDbContext _db;
    private readonly IWebHostEnvironment _env;

    public AdminProductsController(ShopDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    // GET /AdminProducts?show=all|visible|hidden|deleted&q=...
    public async Task<IActionResult> Index(string show = "active", string? q = null)
    {
        var query = _db.Products.Include(p => p.Category).AsQueryable();
        query = show switch
        {
            "visible" => query.Where(p => !p.IsDeleted && !p.IsHidden),
            "hidden" => query.Where(p => !p.IsDeleted && p.IsHidden),
            "deleted" => query.Where(p => p.IsDeleted),
            "all" => query,
            _ => query.Where(p => !p.IsDeleted)
        };
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(p => p.Name.Contains(q));
        ViewBag.Show = show;
        ViewBag.Q = q;
        return View(await query.OrderBy(p => p.Category!.Name).ThenBy(p => p.Name).ToListAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Create() => View("Form", await WithCategories(new ProductFormViewModel()));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductFormViewModel model)
    {
        await ValidateCommonAsync(model);
        if (!ModelState.IsValid) return View("Form", await WithCategories(model));

        var product = new Product();
        Apply(model, product);
        var uploaded = await SaveImageAsync(model);
        product.ImageUrl = uploaded ?? model.ImageUrl!.Trim();
        _db.Products.Add(product);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (IsDuplicateName(ex))
        {
            // Two admins saved the same name at the same moment: the unique index stopped the second one.
            DeleteUpload(uploaded);
            ModelState.AddModelError(nameof(model.Name), "Another product already has this name.");
            return View("Form", await WithCategories(model));
        }

        TempData["Success"] = $"\"{product.Name}\" was added to the catalog.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var p = await _db.Products.FindAsync(id);
        if (p == null || p.IsDeleted) return NotFound();
        var vm = new ProductFormViewModel
        {
            Id = p.Id, Name = p.Name, Description = p.Description, CategoryId = p.CategoryId, Price = p.Price,
            StockQuantity = p.StockQuantity, OriginalStockQuantity = p.StockQuantity, Specifications = p.Specifications, ImageUrl = p.ImageUrl, IsHidden = p.IsHidden
        };
        return View("Form", await WithCategories(vm));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ProductFormViewModel model)
    {
        var p = await _db.Products.FindAsync(id);
        if (p == null || p.IsDeleted) return NotFound();
        model.Id = id;

        await ValidateCommonAsync(model);
        if (!ModelState.IsValid) return View("Form", await WithCategories(model));

        // Stock is changed with a compare-and-swap UPDATE ("set to 15 only if it is still the 10 I saw"),
        // inside the same transaction as the other fields. A customer who bought meanwhile is never overwritten,
        // and sending the same form twice cannot apply the change twice.
        int shown = model.OriginalStockQuantity ?? p.StockQuantity;
        int wanted = model.StockQuantity!.Value;
        await using var tx = await _db.Database.BeginTransactionAsync();
        if (wanted != shown)
        {
            int rows = await _db.Products.Where(x => x.Id == id && x.StockQuantity == shown)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.StockQuantity, wanted));
            if (rows == 0)
            {
                int current = await _db.Products.Where(x => x.Id == id).Select(x => x.StockQuantity).FirstAsync();
                if (current != wanted)   // (equal = this exact form was already saved a moment ago)
                {
                    await tx.RollbackAsync();
                    ModelState.Remove(nameof(model.StockQuantity));
                    ModelState.Remove(nameof(model.OriginalStockQuantity));
                    model.StockQuantity = model.OriginalStockQuantity = current;
                    ModelState.AddModelError(nameof(model.StockQuantity),
                        $"The stock changed while you were editing (it is {current} now, e.g. because of a sale). " +
                        "Nothing was saved - check the number and save again.");
                    return View("Form", await WithCategories(model));
                }
            }
        }

        Apply(model, p, setStock: false);
        var oldImage = p.ImageUrl;
        var uploaded = await SaveImageAsync(model);
        if (uploaded != null) p.ImageUrl = uploaded;
        else if (!string.IsNullOrWhiteSpace(model.ImageUrl)) p.ImageUrl = model.ImageUrl.Trim();
        try
        {
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch (DbUpdateException ex) when (IsDuplicateName(ex))
        {
            await tx.RollbackAsync();
            DeleteUpload(uploaded);
            ModelState.AddModelError(nameof(model.Name), "Another product already has this name.");
            return View("Form", await WithCategories(model));
        }
        // The replaced picture is deleted when it was an upload that no other product still uses.
        if (oldImage != p.ImageUrl && !await _db.Products.AnyAsync(x => x.ImageUrl == oldImage))
            DeleteUpload(oldImage);

        TempData["Success"] = $"\"{p.Name}\" was updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleHidden(int id)
    {
        var p = await _db.Products.FindAsync(id);
        if (p == null || p.IsDeleted) return NotFound();
        p.IsHidden = !p.IsHidden;
        await _db.SaveChangesAsync();
        TempData["Success"] = p.IsHidden
            ? $"\"{p.Name}\" is now hidden from the catalog and the AI assistant."
            : $"\"{p.Name}\" is visible again.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Removes a product from the shop. It is a soft delete, so previous orders stay intact.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var p = await _db.Products.FindAsync(id);
        if (p == null || p.IsDeleted) return NotFound();
        // Both changes succeed or fail together: mark as removed + drop it from open carts.
        await using var tx = await _db.Database.BeginTransactionAsync();
        p.IsDeleted = true;
        await _db.SaveChangesAsync();
        await _db.CartItems.Where(i => i.ProductId == id).ExecuteDeleteAsync();
        await tx.CommitAsync();
        TempData["Success"] = $"\"{p.Name}\" was removed. Previous orders that contain it were kept.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id)
    {
        var p = await _db.Products.FindAsync(id);
        if (p == null || !p.IsDeleted) return NotFound();
        if (await _db.Products.AnyAsync(x => x.Name == p.Name && !x.IsDeleted))
        {
            TempData["Error"] = $"Cannot restore \"{p.Name}\": another active product already uses this name. Rename that product first.";
            return RedirectToAction(nameof(Index), new { show = "deleted" });
        }
        p.IsDeleted = false;
        p.IsHidden = true;   // restored products come back hidden, so the admin can review them first
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (IsDuplicateName(ex))
        {
            TempData["Error"] = $"Cannot restore \"{p.Name}\": another active product already uses this name. Rename that product first.";
            return RedirectToAction(nameof(Index), new { show = "deleted" });
        }
        TempData["Success"] = $"\"{p.Name}\" was restored (hidden). Un-hide it to show it in the catalog.";
        return RedirectToAction(nameof(Index), new { show = "hidden" });
    }

    // ----- stock replenishment -----
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Restock(RestockViewModel model)
    {
        var p = await _db.Products.FindAsync(model.ProductId);
        if (p == null || p.IsDeleted) return NotFound();
        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            return RedirectToAction(nameof(Index));
        }
        var amount = model.Amount!.Value;
        // Atomic increment, safe even while customers are buying.
        await _db.Products.Where(x => x.Id == p.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.StockQuantity, x => x.StockQuantity + amount));
        TempData["Success"] = $"Added {amount} unit(s) to \"{p.Name}\".";
        return RedirectToAction(nameof(Index));
    }

    // ----- discounts -----
    [HttpGet]
    public async Task<IActionResult> Discount(int id)
    {
        var p = await _db.Products.FindAsync(id);
        if (p == null || p.IsDeleted) return NotFound();
        var start = p.DiscountStart ?? DateTime.Today;
        return View(new DiscountViewModel
        {
            ProductId = p.Id, ProductName = p.Name, Price = p.Price,
            Percent = p.DiscountPercent, Start = start, End = p.DiscountEnd ?? start.AddDays(7).AddMinutes(-1)
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Discount(DiscountViewModel model)
    {
        var p = await _db.Products.FindAsync(model.ProductId);
        if (p == null || p.IsDeleted) return NotFound();
        model.ProductName = p.Name;
        model.Price = p.Price;
        if (!ModelState.IsValid) return View(model);

        p.DiscountPercent = model.Percent;
        p.DiscountStart = model.Start;
        p.DiscountEnd = model.End;
        await _db.SaveChangesAsync();
        TempData["Success"] = $"{model.Percent}% discount saved for \"{p.Name}\" ({model.Start:dd/MM HH:mm} - {model.End:dd/MM HH:mm}).";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveDiscount(int id)
    {
        var p = await _db.Products.FindAsync(id);
        if (p == null || p.IsDeleted) return NotFound();
        p.DiscountPercent = null;
        p.DiscountStart = p.DiscountEnd = null;
        await _db.SaveChangesAsync();
        TempData["Success"] = $"The discount on \"{p.Name}\" was removed.";
        return RedirectToAction(nameof(Index));
    }

    // ----- helpers -----
    private async Task ValidateCommonAsync(ProductFormViewModel model)
    {
        if (model.ImageFile is { Length: 0 }) model.ImageFile = null;   // an empty file is the same as no file
        if (model.Id == null && model.ImageFile == null && string.IsNullOrWhiteSpace(model.ImageUrl) && ModelState.IsValid)
            ModelState.AddModelError(nameof(model.ImageUrl), "Please provide an image URL or upload an image");

        if (model.CategoryId is int cid && !await _db.Categories.AnyAsync(c => c.Id == cid))
            ModelState.AddModelError(nameof(model.CategoryId), "The selected category does not exist.");

        var name = model.Name?.Trim() ?? "";
        if (await _db.Products.AnyAsync(p => p.Name == name && !p.IsDeleted && p.Id != model.Id))
            ModelState.AddModelError(nameof(model.Name), "Another product already has this name.");

        if (model.ImageFile != null)
        {
            var ext = Path.GetExtension(model.ImageFile.FileName).ToLowerInvariant();
            if (!AllowedImageExtensions.Contains(ext))
                ModelState.AddModelError(nameof(model.ImageFile), "Only JPG, PNG, WEBP or GIF images are allowed.");
            if (model.ImageFile.Length > MaxImageBytes)
                ModelState.AddModelError(nameof(model.ImageFile), "The image must be smaller than 2 MB.");
            else if (AllowedImageExtensions.Contains(ext) && !await LooksLikeImageAsync(model.ImageFile, ext))
                ModelState.AddModelError(nameof(model.ImageFile), "This file is not a real image of that type. Please choose a JPG, PNG, WEBP or GIF picture.");
        }
        if (!string.IsNullOrWhiteSpace(model.ImageUrl))
        {
            var url = model.ImageUrl.Trim();
            bool localPath = url.StartsWith('/') && !url.StartsWith("//");
            bool webUrl = Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
                          (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
            if (!localPath && !webUrl)
                ModelState.AddModelError(nameof(model.ImageUrl), "Image URL must start with / (a file of this site) or with http:// or https://");
        }
    }

    private static void Apply(ProductFormViewModel m, Product p, bool setStock = true)
    {
        p.Name = m.Name.Trim();
        p.Description = m.Description.Trim();
        p.CategoryId = m.CategoryId!.Value;
        p.Price = m.Price!.Value;
        if (setStock) p.StockQuantity = m.StockQuantity!.Value;
        p.Specifications = m.Specifications.Trim().Replace("\r\n", "\n");
        p.IsHidden = m.IsHidden;
    }

    private async Task<string?> SaveImageAsync(ProductFormViewModel model)
    {
        if (model.ImageFile == null || model.ImageFile.Length == 0) return null;
        var ext = Path.GetExtension(model.ImageFile.FileName).ToLowerInvariant();
        var fileName = $"{Guid.NewGuid():N}{ext}";
        var folder = Path.Combine(_env.WebRootPath, "uploads");
        Directory.CreateDirectory(folder);
        await using var stream = System.IO.File.Create(Path.Combine(folder, fileName));
        await model.ImageFile.CopyToAsync(stream);
        return $"/uploads/{fileName}";
    }

    /// <summary>
    /// Checks the first bytes of the upload (the file "signature"), because a file name can lie:
    /// renaming virus.exe to photo.jpg does not make it a picture.
    /// </summary>
    private static async Task<bool> LooksLikeImageAsync(IFormFile file, string ext)
    {
        var head = new byte[12];
        await using var stream = file.OpenReadStream();
        int n = await stream.ReadAtLeastAsync(head, head.Length, throwOnEndOfStream: false);
        bool Starts(params byte[] signature) => n >= signature.Length && head.Take(signature.Length).SequenceEqual(signature);

        return ext switch
        {
            ".jpg" or ".jpeg" => Starts(0xFF, 0xD8, 0xFF),
            ".png" => Starts(0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A),
            ".gif" => Starts(0x47, 0x49, 0x46, 0x38, 0x37, 0x61) || Starts(0x47, 0x49, 0x46, 0x38, 0x39, 0x61),   // GIF87a / GIF89a
            ".webp" => Starts(0x52, 0x49, 0x46, 0x46) && n >= 12 && head.Skip(8).Take(4).SequenceEqual("WEBP"u8.ToArray()),
            _ => false
        };
    }

    /// <summary>Deletes a file this controller saved in wwwroot/uploads. Anything else (seed photos, web URLs) is left alone.</summary>
    private void DeleteUpload(string? imageUrl)
    {
        if (string.IsNullOrEmpty(imageUrl) || !imageUrl.StartsWith("/uploads/")) return;
        var path = Path.Combine(_env.WebRootPath, "uploads", Path.GetFileName(imageUrl));   // file name only: no "../"
        try { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); }
        catch (IOException) { /* a leftover file is harmless */ }
    }

    /// <summary>SQL Server errors 2601 / 2627 = a unique index refused the row.</summary>
    private static bool IsDuplicateName(DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 };

    private async Task<ProductFormViewModel> WithCategories(ProductFormViewModel vm)
    {
        vm.Categories = await _db.Categories.OrderBy(c => c.Name)
            .Select(c => new SelectListItem(c.Name, c.Id.ToString())).ToListAsync();
        return vm;
    }
}
