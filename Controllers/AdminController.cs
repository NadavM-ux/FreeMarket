using AiShop.Data;
using AiShop.Models;
using AiShop.Services;
using AiShop.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AiShop.Controllers;

[Authorize(Roles = Role.Admin)]
public class AdminController : Controller
{
    private readonly ShopDbContext _db;
    private readonly AiFailureSwitch _aiSwitch;
    private readonly AiOptions _ai;
    private readonly IPayPalGateway _payPal;

    public AdminController(ShopDbContext db, AiFailureSwitch aiSwitch, IOptionsMonitor<AiOptions> ai, IPayPalGateway payPal)
    {
        _payPal = payPal;
        _db = db;
        _aiSwitch = aiSwitch;
        _ai = ai.CurrentValue;
    }

    public async Task<IActionResult> Index()
    {
        var products = _db.Products.Where(p => !p.IsDeleted);
        var vm = new AdminDashboardViewModel
        {
            VisibleProducts = await products.CountAsync(p => !p.IsHidden),
            HiddenProducts = await products.CountAsync(p => p.IsHidden),
            OutOfStock = await products.CountAsync(p => !p.IsHidden && p.StockQuantity == 0),
            Customers = await _db.Users.CountAsync(u => u.Role!.Name == Role.Customer),
            Orders = await _db.Orders.CountAsync(),
            PendingOrders = await _db.Orders.CountAsync(o => o.Status == OrderStatus.Pending),
            Revenue = await _db.Orders.Where(o => o.PaymentStatus == "Paid").SumAsync(o => (decimal?)o.Total) ?? 0,
            AiFailureSimulated = _aiSwitch.SimulateFailure || _ai.SimulateFailure,
            AiConfigured = !string.IsNullOrWhiteSpace(_ai.ApiKey) || _ai.IsLocalEndpoint,
            AiModel = string.Join(" → ", new[] { _ai.Model }.Concat(_ai.FallbackModels)),   // main model, then the fallbacks
            UsesPayPalApi = _payPal.UsesPayPalApi,
            CardOrders = await _db.Orders.CountAsync(o => o.PaymentMethod == PaymentRequest.Card),
            PayPalOrders = await _db.Orders.CountAsync(o => o.PaymentMethod == PaymentRequest.PayPal),
            LowStock = await products.Where(p => !p.IsHidden && p.StockQuantity <= 5)
                .Include(p => p.Category).OrderBy(p => p.StockQuantity).Take(8).ToListAsync()
        };
        return View(vm);
    }

    /// <summary>Turns the simulated AI outage on/off (for demonstrating the failure scenario).</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ToggleAiFailure()
    {
        _aiSwitch.SimulateFailure = !_aiSwitch.SimulateFailure;
        TempData["Info"] = _aiSwitch.SimulateFailure
            ? "AI failure simulation is ON - the chat will return an error, the shop keeps working."
            : "AI failure simulation is OFF.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Asks PayPal for an access token, so the admin can check the sandbox keys without buying anything.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> TestPayPal(CancellationToken ct)
    {
        try { TempData["Success"] = await _payPal.CheckConnectionAsync(ct); }
        catch (PayPalUnavailableException ex) { TempData["Error"] = "PayPal connection failed: " + ex.Message; }
        return RedirectToAction(nameof(Index));
    }

    // GET /Admin/Email  -> is the mail server connected, and what was sent
    public IActionResult Email([FromServices] EmailSender sender, [FromServices] IOptionsSnapshot<SmtpOptions> smtp) =>
        View(new AdminEmailViewModel(smtp.Value.IsConfigured, smtp.Value.Host, smtp.Value.Port, smtp.Value.OutboxFolder, sender.Recent));

    /// <summary>Sends one email right now and shows the result or the exact problem.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> TestEmail(string? to, [FromServices] EmailSender sender, [FromServices] ShopEmails emails, CancellationToken ct)
    {
        to = to?.Trim() ?? "";
        if (to.Length is 0 or > 120 || !System.Net.Mail.MailAddress.TryCreate(to, out var parsed) || parsed.Address != to)
        {
            TempData["Error"] = "Please enter a valid email address.";
            return RedirectToAction(nameof(Email));
        }
        var entry = await sender.DeliverAsync(emails.Test(to), ct);
        if (entry.Result == "Sent") TempData["Success"] = $"The test email was sent to {to}. Check the inbox and the spam folder.";
        else if (entry.Result == "Saved") TempData["Info"] = $"The test email was saved, not sent: {entry.Detail}.";
        else TempData["Error"] = $"The test email was not sent. {entry.Detail}";
        return RedirectToAction(nameof(Email));
    }

    /// <summary>Shows one of the last emails as the customer sees it.</summary>
    public IActionResult EmailPreview(int id, [FromServices] EmailSender sender)
    {
        var entry = sender.Recent.FirstOrDefault(e => e.Id == id);
        return entry == null ? NotFound() : Content(entry.Message.Html, "text/html; charset=utf-8");
    }

    /// <summary>
    /// Sends one real question to the AI provider and reports what happened, so the admin can check
    /// the connection (key, model name, network) without opening the chat.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> TestAi([FromServices] AiAssistantService ai, [FromServices] CatalogService catalog,
        CancellationToken ct)
    {
        const string question = "Which product in the catalog is the cheapest? Answer in one short sentence.";
        var products = (await catalog.GetRelevantForAiAsync(question)).Take(5).ToList();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var answer = await ai.AskAsync(question, products, Array.Empty<ChatTurn>(), Array.Empty<string>(), ct);
            var text = answer.Answer.Trim();
            var note = answer.AnsweredBy == _ai.Model ? "" : $" (the main model \"{_ai.Model}\" did not answer, so a fallback model was used)";
            TempData["Success"] = $"AI connection works. Model \"{answer.AnsweredBy}\" answered in {watch.ElapsedMilliseconds} ms{note}: " +
                                  $"\"{(text.Length <= 160 ? text : text[..160] + "…")}\"";
        }
        catch (AiUnavailableException ex)
        {
            TempData["Error"] = $"AI connection failed ({ex.StatusCode}{(ex.Model == null ? "" : ", last model tried: " + ex.Model)}): {ex.Message}" +
                                (ex.ProviderDetail == null ? "" : $" The provider said: {ex.ProviderDetail}");
        }
        return RedirectToAction(nameof(Index));
    }
}
