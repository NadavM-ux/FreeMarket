using System.Text.Json;
using AiShop.Data;
using AiShop.Models;
using AiShop.Services;
using AiShop.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiShop.Controllers;

/// <summary>
/// Checkout and payment. Customers only, HTTPS only.
///   Card:   POST Confirm                       -> order
///   PayPal: POST Confirm -> PayPal's page -> GET PayPalReturn -> order   (or GET PayPalCancel)
/// </summary>
[Authorize(Roles = Role.Customer)]
[RequireHttps]
public class CheckoutController : Controller
{
    private readonly ShopDbContext _db;
    private readonly CartService _cart;
    private readonly CheckoutService _checkout;
    private readonly IPayPalGateway _payPal;
    private readonly ShopEmails _emails;

    public CheckoutController(ShopDbContext db, CartService cart, CheckoutService checkout, IPayPalGateway payPal, ShopEmails emails)
    {
        _emails = emails;
        _payPal = payPal;
        _db = db;
        _cart = cart;
        _checkout = checkout;
    }

    // GET /Checkout  -> checkout of the whole cart
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var raw = await _cart.GetRawAsync();
        if (raw.Count == 0)
        {
            TempData["Error"] = "Your cart is empty. Add some products first.";
            return RedirectToAction("Index", "Cart");
        }
        var vm = await NewCheckoutAsync("cart", null, 1);
        vm.Summary = await _cart.BuildViewModelAsync(raw);
        return View(vm);
    }

    // GET /Checkout/BuyNow?productId=5&quantity=1  -> checkout of a single product
    [HttpGet]
    public async Task<IActionResult> BuyNow(int productId, int quantity = 1)
    {
        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == productId && !p.IsHidden && !p.IsDeleted);
        if (product == null) return NotFound();
        if (quantity < 1 || quantity > CartService.MaxQuantityPerLine)
        {
            TempData["Error"] = $"Quantity must be between 1 and {CartService.MaxQuantityPerLine}.";
            return RedirectToAction("Details", "Products", new { id = productId });
        }
        if (product.StockQuantity < quantity)
        {
            TempData["Error"] = product.StockQuantity == 0
                ? $"\"{product.Name}\" is out of stock."
                : $"Only {product.StockQuantity} unit(s) of \"{product.Name}\" are in stock.";
            return RedirectToAction("Details", "Products", new { id = productId });
        }

        var vm = await NewCheckoutAsync("buynow", productId, quantity);
        vm.Summary = await _cart.BuildViewModelAsync(new Dictionary<int, int> { [productId] = quantity });
        return View("Index", vm);
    }

    // POST /Checkout/Confirm  -> "Confirm Payment"
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(CheckoutViewModel model)
    {
        var userId = User.GetUserId()!.Value;

        // Repeated confirmation (double click / refresh / back+resubmit) -> show the existing order.
        var existing = await _checkout.FindByCheckoutIdAsync(model.CheckoutId, userId);
        if (existing != null)
        {
            TempData["Info"] = "This payment was already processed - here is your order.";
            return RedirectToAction(nameof(Confirmation), new { id = existing.Id });
        }
        if (model.CheckoutId == Guid.Empty)
            return BadRequest();

        // The server decides WHAT is bought and at WHICH price (never trust the browser).
        Dictionary<int, int> lines = model.Mode == "buynow" && model.BuyNowProductId is int pid
            ? new() { [pid] = model.BuyNowQuantity }
            : await _cart.GetRawAsync();
        model.Summary = await _cart.BuildViewModelAsync(lines);
        bool byPayPal = model.PaymentMethod == PaymentRequest.PayPal;

        var cardDigits = new string((model.CardNumber ?? "").Where(char.IsDigit).ToArray());
        if (byPayPal)
        {
            // The card fields are not used, so their "is required" messages do not count.
            foreach (var field in CardFields) ModelState.Remove(field);
        }
        else if (ModelState.IsValid)
        {
            CheckCard(model, cardDigits);
        }
        if (lines.Count == 0)
        {
            // Empty cart: maybe a parallel copy of this very request has just finished the order.
            if (await RedirectIfAlreadyPlacedAsync(model.CheckoutId, userId) is { } done) return done;
            ModelState.AddModelError("", "Your cart is empty.");
        }

        if (!ModelState.IsValid) return RedisplayWithoutSecrets(model);
        if (byPayPal) return await StartPayPalAsync(model, lines);

        var result = await _checkout.PlaceOrderAsync(userId, model.CheckoutId, lines,
            clearCart: model.Mode != "buynow", model.DisplayedTotal,
            new PaymentRequest(PaymentRequest.Card, CardDigits: cardDigits), model.ShippingName.Trim(), model.ShippingAddress.Trim());

        if (!result.Success)
        {
            // "Out of stock" / "cart changed" can be caused by a parallel copy of this same request that won.
            if (await RedirectIfAlreadyPlacedAsync(model.CheckoutId, userId) is { } done) return done;
            foreach (var e in result.Errors) ModelState.AddModelError("", e);
            model.Summary = await _cart.BuildViewModelAsync(lines);   // show fresh stock problems
            return RedisplayWithoutSecrets(model);
        }

        if (result.AlreadyProcessed) TempData["Info"] = "This payment was already processed - here is your order.";
        else
        {
            TempData["Success"] = "Payment approved. Your order has been placed.";
            await _emails.OrderPlacedAsync(result.OrderId!.Value);
        }
        // Post/Redirect/Get: refreshing the confirmation page does not re-submit the payment.
        return RedirectToAction(nameof(Confirmation), new { id = result.OrderId });
    }

    // ---------- PayPal ----------

    /// <summary>Step 1: our server opens a payment at PayPal, remembers the checkout in the session and sends the browser to PayPal.
    /// Nothing is charged and no stock is taken yet.</summary>
    private async Task<IActionResult> StartPayPalAsync(CheckoutViewModel model, Dictionary<int, int> lines)
    {
        if (model.Summary.Total != model.DisplayedTotal)
            ModelState.AddModelError("", $"The order total changed to {model.Summary.Total:C}. Please review the updated total and confirm again.");
        foreach (var line in model.Summary.Lines.Where(l => l.Problem != null))
            ModelState.AddModelError("", $"{line.Name}: {line.Problem}");
        if (!ModelState.IsValid) return RedisplayWithoutSecrets(model);

        try
        {
            var payment = await _payPal.CreateAsync(model.Summary.Total, model.CheckoutId,
                returnUrl: Url.Action(nameof(PayPalReturn), "Checkout", null, Request.Scheme)!,
                cancelUrl: Url.Action(nameof(PayPalCancel), "Checkout", null, Request.Scheme)!);
            var pending = new PendingPayPalCheckout(model.CheckoutId, model.Mode, model.BuyNowProductId, model.BuyNowQuantity,
                lines, model.Summary.Total, model.ShippingName.Trim(), model.ShippingAddress.Trim());
            HttpContext.Session.SetString(PendingKey(payment.Id), JsonSerializer.Serialize(pending));
            return Redirect(payment.ApproveUrl);
        }
        catch (PayPalUnavailableException ex)
        {
            ModelState.AddModelError("", ex.Message + " Nothing was charged. You can try again or pay by card.");
            return RedisplayWithoutSecrets(model);
        }
    }

    // GET /Checkout/PayPalReturn?token=...  -> step 2: PayPal sends the customer back here after the approval.
    // The address alone proves nothing: the money is taken by the server-to-server capture inside PlaceOrderAsync.
    [HttpGet]
    public async Task<IActionResult> PayPalReturn(string? token)
    {
        var userId = User.GetUserId()!.Value;
        if (ReadPending(token) is not { } pending) return PayPalSessionExpired();

        var result = await _checkout.PlaceOrderAsync(userId, pending.CheckoutId, pending.Lines,
            clearCart: pending.Mode != "buynow", pending.Total,
            new PaymentRequest(PaymentRequest.PayPal, PayPalOrderId: token), pending.ShippingName, pending.ShippingAddress);

        if (!result.Success)
        {
            if (await RedirectIfAlreadyPlacedAsync(pending.CheckoutId, userId) is { } done) return done;
            if (!result.CanRetry) HttpContext.Session.Remove(PendingKey(token!));
            foreach (var e in result.Errors) ModelState.AddModelError("", e);
            return await BackToCheckoutAsync(pending, result.CanRetry ? Url.Action(nameof(PayPalReturn), new { token }) : null);
        }

        // The pending checkout stays in the session: refreshing this address finds the finished order again.
        if (result.AlreadyProcessed) TempData["Info"] = "This payment was already processed - here is your order.";
        else
        {
            TempData["Success"] = "PayPal payment approved. Your order has been placed.";
            await _emails.OrderPlacedAsync(result.OrderId!.Value);
        }
        return RedirectToAction(nameof(Confirmation), new { id = result.OrderId });
    }

    // GET /Checkout/PayPalCancel?token=...  -> the customer pressed "cancel" on PayPal's page
    [HttpGet]
    public async Task<IActionResult> PayPalCancel(string? token)
    {
        if (ReadPending(token) is not { } pending) return PayPalSessionExpired();
        HttpContext.Session.Remove(PendingKey(token!));
        ModelState.AddModelError("", "You cancelled the PayPal payment. Nothing was charged and your items are still here.");
        return await BackToCheckoutAsync(pending, null);
    }

    // GET /Checkout/PayPalDemo?token=...  -> the demo wallet: plays the role of PayPal's page when no keys are configured
    [HttpGet]
    public IActionResult PayPalDemo(string? token, [FromServices] IServiceProvider services)
    {
        var demo = services.GetService<PayPalDemoGateway>();
        if (token == null || demo?.AmountOf(token) is not decimal amount || ReadPending(token) == null) return PayPalSessionExpired();
        return View(new PayPalDemoViewModel(token, amount, demo.CancelUrlOf(token)!));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult PayPalDemo(string token, bool approve, [FromServices] IServiceProvider services)
    {
        var next = ReadPending(token) == null ? null : services.GetService<PayPalDemoGateway>()?.Decide(token, approve);
        return next == null ? PayPalSessionExpired() : Redirect(next);
    }

    private static string PendingKey(string payPalOrderId) => "PayPal:" + payPalOrderId;

    private PendingPayPalCheckout? ReadPending(string? token)
    {
        var json = string.IsNullOrEmpty(token) ? null : HttpContext.Session.GetString(PendingKey(token));
        return json == null ? null : JsonSerializer.Deserialize<PendingPayPalCheckout>(json);
    }

    private IActionResult PayPalSessionExpired()
    {
        TempData["Error"] = "This PayPal payment is no longer open. If you did not get an order confirmation, nothing was charged.";
        return RedirectToAction("Index", "Cart");
    }

    /// <summary>Shows the checkout page again with the same items and shipping details.</summary>
    private async Task<IActionResult> BackToCheckoutAsync(PendingPayPalCheckout pending, string? retryUrl)
    {
        var vm = await NewCheckoutAsync(pending.Mode, pending.BuyNowProductId, pending.BuyNowQuantity);
        vm.CheckoutId = pending.CheckoutId;
        vm.PaymentMethod = PaymentRequest.PayPal;
        vm.ShippingName = pending.ShippingName;
        vm.ShippingAddress = pending.ShippingAddress;
        vm.RetryUrl = retryUrl;
        vm.Summary = await _cart.BuildViewModelAsync(pending.Mode == "buynow" ? pending.Lines : await _cart.GetRawAsync());
        return View("Index", vm);
    }

    // GET /Checkout/Confirmation/12
    [HttpGet]
    public async Task<IActionResult> Confirmation(int id)
    {
        var userId = User.GetUserId();
        var order = await _db.Orders.Include(o => o.Items).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == id && o.UserId == userId);
        if (order == null) return NotFound();
        return View(order);
    }

    private async Task<IActionResult?> RedirectIfAlreadyPlacedAsync(Guid checkoutId, int userId)
    {
        var existing = await _checkout.FindByCheckoutIdAsync(checkoutId, userId);
        if (existing == null) return null;
        TempData["Info"] = "This payment was already processed - here is your order.";
        return RedirectToAction(nameof(Confirmation), new { id = existing.Id });
    }

    private async Task<CheckoutViewModel> NewCheckoutAsync(string mode, int? productId, int qty)
    {
        var user = await _db.Users.FirstAsync(u => u.Id == User.GetUserId());
        return new CheckoutViewModel
        {
            CheckoutId = Guid.NewGuid(),     // new idempotency key for this checkout attempt
            Mode = mode,
            BuyNowProductId = productId,
            BuyNowQuantity = qty,
            ShippingName = user.FullName,
            ShippingAddress = user.Address ?? "",
            CardHolder = user.FullName,
            UsesPayPalApi = _payPal.UsesPayPalApi
        };
    }

    private static readonly string[] CardFields =
        { nameof(CheckoutViewModel.CardHolder), nameof(CheckoutViewModel.CardNumber), nameof(CheckoutViewModel.Expiry), nameof(CheckoutViewModel.Cvv) };

    private void CheckCard(CheckoutViewModel model, string digits)
    {
        if (digits.Length is not (15 or 16) || !PaymentSimulator.PassesLuhn(digits))
            ModelState.AddModelError(nameof(model.CardNumber), "This card number is not valid (checksum failed). Try 4242 4242 4242 4242.");
        else if (PaymentSimulator.FindTestCard(digits) == null)
            ModelState.AddModelError(nameof(model.CardNumber), "This shop accepts test cards only. Please never type a real card here: choose one from the list below.");
        else if (model.Cvv.Length != PaymentSimulator.CvvLength(digits))
            ModelState.AddModelError(nameof(model.Cvv), $"This card has a {PaymentSimulator.CvvLength(digits)}-digit security code.");
        if (!IsExpiryValid(model.Expiry))
            ModelState.AddModelError(nameof(model.Expiry), "This card has expired.");
    }

    private IActionResult RedisplayWithoutSecrets(CheckoutViewModel model)
    {
        // Never echo the card number or the CVV back to the browser: the customer types them again.
        // (Their error messages are kept, only the typed values are dropped.)
        ClearValueKeepErrors(nameof(model.CardNumber));
        ClearValueKeepErrors(nameof(model.Cvv));
        model.CardNumber = "";
        model.Cvv = "";
        model.UsesPayPalApi = _payPal.UsesPayPalApi;
        model.RetryUrl = null;
        return View("Index", model);
    }

    private void ClearValueKeepErrors(string key)
    {
        var errors = ModelState.TryGetValue(key, out var entry)
            ? entry.Errors.Select(e => e.ErrorMessage).ToList()
            : new List<string>();
        ModelState.Remove(key);                                  // forgets the value the browser sent
        foreach (var error in errors) ModelState.AddModelError(key, error);
    }

    private static bool IsExpiryValid(string? expiry)
    {
        if (string.IsNullOrEmpty(expiry) || expiry.Length != 5) return false;
        if (!int.TryParse(expiry[..2], out var month) || !int.TryParse(expiry[3..], out var year)) return false;
        var lastDay = new DateTime(2000 + year, month, 1).AddMonths(1).AddDays(-1);
        return lastDay >= DateTime.Today;
    }
}
