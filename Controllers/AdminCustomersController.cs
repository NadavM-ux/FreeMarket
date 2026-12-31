using AiShop.Data;
using AiShop.Models;
using AiShop.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiShop.Controllers;

[Authorize(Roles = Role.Admin)]
public class AdminCustomersController : Controller
{
    private readonly ShopDbContext _db;
    public AdminCustomersController(ShopDbContext db) => _db = db;

    public async Task<IActionResult> Index(string? q = null)
    {
        var query = _db.Users.Where(u => u.Role!.Name == Role.Customer);
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(u => u.FullName.Contains(q) || u.Email.Contains(q));
        ViewBag.Q = q;
        var rows = await query.OrderBy(u => u.FullName).Select(u => new CustomerRowViewModel
        {
            Id = u.Id, FullName = u.FullName, Email = u.Email, Phone = u.Phone, CreatedAt = u.CreatedAt,
            OrderCount = u.Orders.Count,
            TotalSpent = u.Orders.Where(o => o.PaymentStatus == "Paid").Sum(o => (decimal?)o.Total) ?? 0
        }).ToListAsync();
        return View(rows);
    }

    public async Task<IActionResult> Details(int id)
    {
        var customer = await _db.Users.FirstOrDefaultAsync(u => u.Id == id && u.Role!.Name == Role.Customer);
        if (customer == null) return NotFound();
        return View(new CustomerDetailsViewModel
        {
            Customer = customer,
            Orders = await _db.Orders.Include(o => o.Items).ThenInclude(i => i.Product).Where(o => o.UserId == id)
                .OrderByDescending(o => o.CreatedAt).ToListAsync()
        });
    }
}
