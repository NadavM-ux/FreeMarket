using Microsoft.Extensions.Caching.Memory;

namespace AiShop.Services;

/// <summary>
/// The built-in demo wallet, used when no PayPal keys are configured. It behaves like PayPal
/// (create, approve on another page, capture, refund) but nothing leaves this computer.
/// </summary>
public class PayPalDemoGateway : IPayPalGateway
{
    public const string Prefix = "DEMO-";

    private enum State { Created, Approved, Declined, Captured }
    private sealed class DemoPayment
    {
        public required decimal Amount { get; init; }
        public required string ReturnUrl { get; init; }
        public required string CancelUrl { get; init; }
        public State State { get; set; } = State.Created;
        public string? CaptureId { get; set; }
    }

    private readonly IMemoryCache _payments;
    public PayPalDemoGateway(IMemoryCache cache) => _payments = cache;

    public bool UsesPayPalApi => false;

    public Task<PayPalOrder> CreateAsync(decimal amount, Guid checkoutId, string returnUrl, string cancelUrl, CancellationToken ct = default)
    {
        var id = NewId();
        _payments.Set(id, new DemoPayment { Amount = amount, ReturnUrl = returnUrl, CancelUrl = cancelUrl }, TimeSpan.FromHours(3));
        return Task.FromResult(new PayPalOrder(id, $"/Checkout/PayPalDemo?token={id}"));
    }

    public Task<PaymentResult> CaptureAsync(string payPalOrderId, CancellationToken ct = default)
    {
        if (!_payments.TryGetValue(payPalOrderId, out DemoPayment? p) || p == null)
            return Task.FromResult(new PaymentResult(false, "This PayPal payment has expired. Nothing was charged."));
        lock (p)
        {
            switch (p.State)
            {
                case State.Approved:
                    p.State = State.Captured;
                    p.CaptureId = NewId();
                    return Task.FromResult(new PaymentResult(true, "PayPal payment approved (demo).", p.CaptureId));
                case State.Captured:     // the same capture asked twice: same answer, like PayPal's idempotency key
                    return Task.FromResult(new PaymentResult(true, "PayPal payment approved (demo).", p.CaptureId));
                case State.Declined:
                    return Task.FromResult(new PaymentResult(false, "PayPal declined the payment (simulated). No money was charged and no stock was reserved."));
                default:
                    return Task.FromResult(new PaymentResult(false, "The PayPal payment was not approved. Nothing was charged."));
            }
        }
    }

    public Task<PaymentResult> RefundAsync(string captureId, CancellationToken ct = default) =>
        Task.FromResult(captureId.StartsWith(Prefix)
            ? new PaymentResult(true, "Refunded (demo).", NewId())
            : new PaymentResult(false, "this order was paid through the PayPal sandbox, but the shop is running without PayPal keys now."));

    public Task<string> CheckConnectionAsync(CancellationToken ct = default) =>
        Task.FromResult("PayPal runs in demo mode: the built-in wallet works with no keys and no internet. " +
                        "Add PayPal:ClientId and PayPal:ClientSecret to user secrets to use PayPal's own sandbox.");

    // ----- used by the demo wallet page (it plays the role of PayPal's website) -----

    public decimal? AmountOf(string id) => _payments.TryGetValue(id, out DemoPayment? p) ? p!.Amount : null;

    /// <summary>The customer pressed a button in the demo wallet. Returns where the browser goes next.</summary>
    public string? Decide(string id, bool approve)
    {
        if (!_payments.TryGetValue(id, out DemoPayment? p) || p == null) return null;
        lock (p)
        {
            if (p.State is State.Created or State.Declined) p.State = approve ? State.Approved : State.Declined;
        }
        return $"{p.ReturnUrl}?token={id}";
    }

    public string? CancelUrlOf(string id) =>
        _payments.TryGetValue(id, out DemoPayment? p) ? $"{p!.CancelUrl}?token={id}" : null;

    private static string NewId() => Prefix + Guid.NewGuid().ToString("N")[..14].ToUpperInvariant();
}
