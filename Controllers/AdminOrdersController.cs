using AiShop.Data;
using AiShop.Models;
using AiShop.Services;
using AiShop.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiShop.Controllers;

[Authorize(Roles = Role.Admin)]
public class AdminOrdersController : Controller
{
    private static readonly OrderStatus[] AdminStatuses =
        { OrderStatus.Pending, OrderStatus.Processing, OrderStatus.Shipped, OrderStatus.Delivered };

    private readonly ShopDbContext _db;
    private readonly ShopEmails _emails;
    public AdminOrdersController(ShopDbContext db, ShopEmails emails)
    {
        _db = db;
        _emails = emails;
    }

    public async Task<IActionResult> Index(OrderStatus? status = null)
    {
        var q = _db.Orders.Include(o => o.User).Include(o => o.Items).AsQueryable();
        if (status != null) q = q.Where(o => o.Status == status);
        return View(new OrderListViewModel
        {
            StatusFilter = status,
            Orders = await q.OrderByDescending(o => o.CreatedAt).ToListAsync()
        });
    }

    public async Task<IActionResult> Details(int id)
    {
        var order = await _db.Orders.Include(o => o.User).Include(o => o.Items).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == id);
        if (order == null) return NotFound();
        // An order only moves forward, so only the later statuses are offered.
        ViewBag.Statuses = AdminStatuses.Where(s => s > order.Status).ToArray();
        return View(order);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, OrderStatus? status)
    {
        var order = await _db.Orders.FindAsync(id);
        if (order == null) return NotFound();
        // status is null when the posted text is not a valid status name (model binding failed).
        if (!ModelState.IsValid || status is not OrderStatus newStatus || !AdminStatuses.Contains(newStatus))
        {
            TempData["Error"] = "Invalid status. Choose Pending, Processing, Shipped or Delivered.";
            return RedirectToAction(nameof(Details), new { id });
        }
        if (order.Status == OrderStatus.Cancelled)
        {
            TempData["Error"] = "This order was cancelled by the customer; its status can no longer change.";
            return RedirectToAction(nameof(Details), new { id });
        }
        // An order only moves forward: Pending -> Processing -> Shipped -> Delivered (steps may be skipped).
        if (newStatus <= order.Status)
        {
            TempData["Error"] = $"This order is already {order.Status}. An order can only move forward " +
                                "(Pending, Processing, Shipped, Delivered).";
            return RedirectToAction(nameof(Details), new { id });
        }
        // Conditional UPDATE: it changes the row only if the order is still in an EARLIER status.
        // If the customer cancelled a moment ago (or another admin already moved it on), nothing is written.
        bool fromProcessing = newStatus > OrderStatus.Processing;
        bool fromShipped = newStatus > OrderStatus.Shipped;
        int changed = await _db.Orders
            .Where(o => o.Id == id && (o.Status == OrderStatus.Pending
                                       || (fromProcessing && o.Status == OrderStatus.Processing)
                                       || (fromShipped && o.Status == OrderStatus.Shipped)))
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, newStatus));
        if (changed == 0)
        {
            TempData["Error"] = "This order changed a moment ago (it was cancelled by the customer or already moved on). Nothing was saved.";
            return RedirectToAction(nameof(Details), new { id });
        }
        await _emails.StatusChangedAsync(id);
        TempData["Success"] = $"Order #{id} is now {newStatus}.";
        return RedirectToAction(nameof(Details), new { id });
    }
}
