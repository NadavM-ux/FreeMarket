using AiShop.Data;
using AiShop.Models;
using AiShop.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiShop.Controllers;

/// <summary>A customer's own orders. A customer can never see another customer's order.</summary>
[Authorize(Roles = Role.Customer)]
public class OrdersController : Controller
{
    private readonly ShopDbContext _db;
    private readonly CheckoutService _checkout;
    private readonly ShopEmails _emails;

    public OrdersController(ShopDbContext db, CheckoutService checkout, ShopEmails emails)
    {
        _emails = emails;
        _db = db;
        _checkout = checkout;
    }

    public async Task<IActionResult> Index()
    {
        var userId = User.GetUserId();
        var orders = await _db.Orders.Include(o => o.Items).ThenInclude(i => i.Product)
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt).ToListAsync();
        return View(orders);
    }

    public async Task<IActionResult> Details(int id)
    {
        var order = await _db.Orders.Include(o => o.Items).ThenInclude(i => i.Product).FirstOrDefaultAsync(o => o.Id == id);
        if (order == null) return NotFound();                       // 404
        if (order.UserId != User.GetUserId()) return Forbid();      // 403: belongs to someone else
        return View(order);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var error = await _checkout.CancelOrderAsync(id, User.GetUserId()!.Value);
        if (error != null) TempData["Error"] = error;
        else
        {
            TempData["Success"] = $"Order #{id} was cancelled, your payment was refunded and the items were returned to stock.";
            await _emails.OrderCancelledAsync(id);
        }
        return RedirectToAction(nameof(Details), new { id });
    }
}
