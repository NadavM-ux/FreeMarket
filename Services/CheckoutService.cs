using System.Data;
using AiShop.Data;
using AiShop.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AiShop.Services;

public class CheckoutResult
{
    public bool Success { get; init; }
    public int? OrderId { get; init; }
    public bool AlreadyProcessed { get; init; }
    /// <summary>The payment provider did not answer, so the same confirmation may simply be tried again.</summary>
    public bool CanRetry { get; init; }
    public List<string> Errors { get; init; } = new();

    public static CheckoutResult Fail(params string[] errors) => new() { Errors = errors.ToList() };
}

/// <summary>
/// Places orders safely:
///  1. Prices and discounts are recalculated on the server (never trusted from the browser).
///  2. Stock is reduced with a CONDITIONAL UPDATE (... WHERE StockQuantity >= @qty) inside a transaction,
///     so two customers buying the last unit at the same time cannot both succeed.
///  3. The payment (test card or PayPal) runs inside the same transaction: a failed payment rolls back the stock.
///  4. A unique CheckoutId (unique index) makes the confirmation idempotent: double click / refresh
///     returns the existing order instead of creating a new one.
/// </summary>
public class CheckoutService
{
    private readonly ShopDbContext _db;
    private readonly PaymentSimulator _cards;
    private readonly IPayPalGateway _payPal;
    private readonly ILogger<CheckoutService> _log;

    public CheckoutService(ShopDbContext db, PaymentSimulator cards, IPayPalGateway payPal, ILogger<CheckoutService> log)
    {
        _db = db;
        _cards = cards;
        _payPal = payPal;
        _log = log;
    }

    public async Task<Order?> FindByCheckoutIdAsync(Guid checkoutId, int userId) =>
        await _db.Orders.FirstOrDefaultAsync(o => o.CheckoutId == checkoutId && o.UserId == userId);

    public async Task<CheckoutResult> PlaceOrderAsync(
        int userId, Guid checkoutId, Dictionary<int, int> lines, bool clearCart, decimal expectedTotal,
        PaymentRequest paymentRequest, string shippingName, string shippingAddress)
    {
        // Idempotency check #1 (fast path): this checkout was already completed.
        var existing = await FindByCheckoutIdAsync(checkoutId, userId);
        if (existing != null)
            return new CheckoutResult { Success = true, OrderId = existing.Id, AlreadyProcessed = true };

        if (lines.Count == 0) return CheckoutResult.Fail("Your cart is empty.");
        if (lines.Values.Any(q => q < 1)) return CheckoutResult.Fail("Every quantity must be at least 1.");
        if (lines.Values.Any(q => q > CartService.MaxQuantityPerLine))
            return CheckoutResult.Fail($"You can buy at most {CartService.MaxQuantityPerLine} units of one product per order.");

        var now = DateTime.Now;
        var ids = lines.Keys.ToList();
        var products = await _db.Products.AsNoTracking().Where(p => ids.Contains(p.Id)).ToListAsync();

        // Re-validate everything on the server with current data.
        var errors = new List<string>();
        foreach (var (pid, qty) in lines)
        {
            var p = products.FirstOrDefault(x => x.Id == pid);
            if (p == null || !p.IsVisible) errors.Add($"{p?.Name ?? "A product in your order"} is no longer available.");
            else if (p.StockQuantity == 0) errors.Add($"\"{p.Name}\" is out of stock.");
            else if (qty > p.StockQuantity) errors.Add($"Only {p.StockQuantity} unit(s) of \"{p.Name}\" are in stock, but you asked for {qty}.");
        }
        if (errors.Count > 0) return new CheckoutResult { Errors = errors };

        var order = new Order
        {
            CheckoutId = checkoutId,
            UserId = userId,
            CreatedAt = now,
            Status = OrderStatus.Pending,
            PaymentStatus = "Paid",
            PaymentMethod = paymentRequest.Method,
            ShippingName = shippingName,
            ShippingAddress = shippingAddress
        };
        foreach (var (pid, qty) in lines)
        {
            var p = products.First(x => x.Id == pid);
            order.Items.Add(new OrderItem
            {
                ProductId = p.Id,
                ProductName = p.Name,
                OriginalUnitPrice = p.Price,
                UnitPrice = Pricing.EffectivePrice(p, now),
                Quantity = qty
            });
        }
        order.Total = order.Items.Sum(i => i.UnitPrice * i.Quantity);

        // The customer must pay exactly the amount that was displayed.
        if (order.Total != expectedTotal)
            return CheckoutResult.Fail($"The order total changed to {order.Total:C} (a price, a discount or your cart changed after this page was opened). " +
                                       "Please review the updated total and confirm again.");

        PaymentResult? paid = null;
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try
        {
            // Atomic, conditional stock reduction. SQL Server locks the row during the UPDATE,
            // so a concurrent buyer waits and then sees the new (lower) stock.
            foreach (var (pid, qty) in lines.OrderBy(l => l.Key))   // fixed order -> no deadlocks
            {
                int rows = await _db.Products
                    .Where(p => p.Id == pid && !p.IsHidden && !p.IsDeleted && p.StockQuantity >= qty)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity - qty));

                if (rows == 0)
                {
                    await tx.RollbackAsync();
                    var name = products.First(x => x.Id == pid).Name;
                    return CheckoutResult.Fail($"Sorry, \"{name}\" was just bought by another customer and there is not enough stock left. Nothing was charged.");
                }
            }

            // Idempotency check #2: a parallel copy of this request held the stock rows and finished first -> do not charge again.
            var finished = await FindByCheckoutIdAsync(checkoutId, userId);
            if (finished != null)
            {
                await tx.RollbackAsync();
                return new CheckoutResult { Success = true, OrderId = finished.Id, AlreadyProcessed = true };
            }

            // Payment. If it fails we roll back -> stock is restored, no order is created.
            var payment = await ChargeAsync(paymentRequest, order.Total);
            if (!payment.Approved)
            {
                await tx.RollbackAsync();
                return CheckoutResult.Fail(payment.Message);
            }
            paid = payment;
            order.PaymentReference = payment.Reference;

            _db.Orders.Add(order);
            if (clearCart)
            {
                await _db.CartItems.Where(i => i.Cart!.UserId == userId && ids.Contains(i.ProductId))
                    .ExecuteDeleteAsync();
            }
            await _db.SaveChangesAsync();   // unique index on CheckoutId protects against duplicates
            await tx.CommitAsync();

            _log.LogInformation("Order {OrderId} created for user {UserId} (checkout {CheckoutId})", order.Id, userId, checkoutId);
            return new CheckoutResult { Success = true, OrderId = order.Id };
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Idempotency check #3 (the database's own): a parallel request with the same CheckoutId won the race.
            await tx.RollbackAsync();
            _db.ChangeTracker.Clear();
            var winner = await FindByCheckoutIdAsync(checkoutId, userId);
            return winner != null
                ? new CheckoutResult { Success = true, OrderId = winner.Id, AlreadyProcessed = true }
                : CheckoutResult.Fail("This checkout was already processed.");
        }
        catch (PayPalUnavailableException ex)
        {
            // We do not know whether PayPal took the money. Nothing is saved, and trying again is safe:
            // PayPal's idempotency key makes a repeated capture return the first answer.
            await tx.RollbackAsync();
            _log.LogWarning(ex, "PayPal did not answer for checkout {CheckoutId}", checkoutId);
            return new CheckoutResult { CanRetry = true, Errors = { ex.Message + " Your order was not placed yet. Please try again: you cannot be charged twice." } };
        }
        catch (Exception ex)
        {
            try { await tx.RollbackAsync(); } catch { /* connection already closed */ }
            _db.ChangeTracker.Clear();
            _log.LogError(ex, "Checkout failed");
            // The payment went through but the order could not be saved -> give the money back.
            var refunded = paid == null || await TryRefundAsync(paymentRequest.Method, paid.Reference);
            return CheckoutResult.Fail(refunded
                ? "An unexpected error occurred while placing the order. Nothing was charged."
                : $"The payment was taken but the order could not be saved. Please contact us with this reference: {paid!.Reference}.");
        }
    }

    /// <summary>One place that knows how each payment method is charged.</summary>
    private async Task<PaymentResult> ChargeAsync(PaymentRequest request, decimal amount) => request.Method switch
    {
        PaymentRequest.Card => _cards.Charge(request.CardDigits ?? "", amount),
        PaymentRequest.PayPal => await _payPal.CaptureAsync(request.PayPalOrderId ?? ""),
        _ => new PaymentResult(false, "Unknown payment method.")
    };

    /// <summary>Gives the money back. A test card has no provider behind it, so only PayPal is really asked.</summary>
    private async Task<PaymentResult> RefundAsync(string method, string? reference)
    {
        if (method != PaymentRequest.PayPal || string.IsNullOrEmpty(reference)) return new(true, "Refunded (simulated).");
        try { return await _payPal.RefundAsync(reference); }
        catch (PayPalUnavailableException ex) { return new(false, ex.Message); }
    }

    private async Task<bool> TryRefundAsync(string method, string? reference)
    {
        var refund = await RefundAsync(method, reference);
        if (!refund.Approved) _log.LogError("Refund of {Reference} failed: {Message}", reference, refund.Message);
        return refund.Approved;
    }

    /// <summary>Bonus feature: a customer cancels a Pending/Processing order, the stock is restored and the payment is refunded.
    /// The status change is a conditional UPDATE, so two parallel cancellations cannot restore the stock twice.</summary>
    public async Task<string?> CancelOrderAsync(int orderId, int userId)
    {
        var order = await _db.Orders.AsNoTracking().Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId);
        if (order == null) return "Order not found.";

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        int changed = await _db.Orders
            .Where(o => o.Id == orderId && o.UserId == userId &&
                        (o.Status == OrderStatus.Pending || o.Status == OrderStatus.Processing))
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, OrderStatus.Cancelled)
                .SetProperty(o => o.PaymentStatus, "Refunded"));
        if (changed == 0)
        {
            await tx.RollbackAsync();
            var current = await _db.Orders.AsNoTracking().Where(o => o.Id == orderId).Select(o => o.Status).FirstAsync();
            return $"Order #{orderId} is already {current} and can no longer be cancelled.";
        }

        foreach (var item in order.Items.OrderBy(i => i.ProductId))
        {
            var qty = item.Quantity;
            await _db.Products.Where(p => p.Id == item.ProductId)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity + qty));
        }

        // Last step before the commit: if PayPal refuses the refund, the cancellation is rolled back too.
        var refund = await RefundAsync(order.PaymentMethod, order.PaymentReference);
        if (!refund.Approved)
        {
            await tx.RollbackAsync();
            return $"Order #{orderId} was not cancelled, because the refund failed: {refund.Message}";
        }
        await tx.CommitAsync();
        return null;
    }
}
