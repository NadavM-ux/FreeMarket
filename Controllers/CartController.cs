using AiShop.Services;
using AiShop.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace AiShop.Controllers;

/// <summary>Shopping cart. Works for guests (session) and customers (database).</summary>
public class CartController : Controller
{
    private readonly CartService _cart;
    public CartController(CartService cart) => _cart = cart;

    // GET /Cart
    [HttpGet]
    public async Task<IActionResult> Index() => View(await _cart.BuildViewModelAsync());

    // POST /Cart/Add  (classic form post from product cards)
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(int productId, int quantity = 1, string? returnUrl = null)
    {
        var error = ModelState.IsValid ? await _cart.AddAsync(productId, quantity) : "Quantity must be a whole number.";
        if (error != null) TempData["Error"] = error;
        else TempData["Success"] = "Added to your cart.";

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
        return RedirectToAction(nameof(Index));
    }

    // POST /Cart/AddJson  (JSON request from JavaScript, e.g. the AI chat "Add to cart" button)
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddJson([FromBody] CartAjaxRequest? req)
    {
        if (req == null || !ModelState.IsValid)
            return BadRequest(new { ok = false, message = "Invalid request." });
        var error = await _cart.AddAsync(req.ProductId, req.Quantity);
        if (error != null) return BadRequest(new { ok = false, message = error });   // HTTP 400
        return Ok(new { ok = true, message = "Added to your cart.", count = await _cart.CountAsync() });
    }

    // POST /Cart/UpdateJson  (quantity +/- buttons on the cart page)
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateJson([FromBody] CartAjaxRequest? req)
    {
        if (req == null || !ModelState.IsValid)
            return BadRequest(new { ok = false, message = "Invalid request." });
        if (req.Quantity < 1)
            return BadRequest(new { ok = false, message = "Quantity must be at least 1. Use the remove button to delete an item." });
        var error = await _cart.SetQuantityAsync(req.ProductId, req.Quantity);
        var vm = await _cart.BuildViewModelAsync();
        var line = vm.Lines.FirstOrDefault(l => l.ProductId == req.ProductId);
        var payload = new
        {
            ok = error == null,
            message = error,
            quantity = line?.Quantity ?? 0,
            lineTotal = line?.LineTotal ?? 0,
            subtotal = vm.Subtotal,
            discount = vm.TotalDiscount,
            total = vm.Total,
            count = vm.ItemCount,
            problem = line?.Problem
        };
        return error == null ? Ok(payload) : BadRequest(payload);
    }

    // POST /Cart/Update  (fallback when JavaScript is disabled)
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(int productId, int quantity)
    {
        var error = !ModelState.IsValid || quantity < 1
            ? "Quantity must be a whole number of at least 1. Use the remove button to delete an item."
            : await _cart.SetQuantityAsync(productId, quantity);
        if (error != null) TempData["Error"] = error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int productId)
    {
        await _cart.RemoveAsync(productId);
        TempData["Success"] = "The item was removed from your cart.";
        return RedirectToAction(nameof(Index));
    }

    // GET /Cart/Count -> {"count": 3}
    [HttpGet]
    public async Task<IActionResult> Count() => Json(new { count = await _cart.CountAsync() });
}
