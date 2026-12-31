namespace AiShop.Services;

/// <summary>A payment opened at PayPal. The customer approves it at <see cref="ApproveUrl"/>.</summary>
public record PayPalOrder(string Id, string ApproveUrl);

/// <summary>PayPal did not answer (network, timeout, wrong keys, server error). Nothing is known to be charged.</summary>
public class PayPalUnavailableException : Exception
{
    public PayPalUnavailableException(string message, Exception? inner = null) : base(message, inner) { }
}

/// <summary>
/// PayPal in three steps:
///   1. <see cref="CreateAsync"/>   our server opens a payment and gets a link
///   2. the customer approves it on PayPal's page and comes back to us
///   3. <see cref="CaptureAsync"/>  our server takes the money (this is the real "charge")
/// Two classes do this: <see cref="PayPalSandboxGateway"/> (the real sandbox API) and
/// <see cref="PayPalDemoGateway"/> (no keys, no internet). Program.cs picks one.
/// </summary>
public interface IPayPalGateway
{
    /// <summary>True = PayPal's own sandbox, false = the built-in demo wallet.</summary>
    bool UsesPayPalApi { get; }

    Task<PayPalOrder> CreateAsync(decimal amount, Guid checkoutId, string returnUrl, string cancelUrl, CancellationToken ct = default);
    Task<PaymentResult> CaptureAsync(string payPalOrderId, CancellationToken ct = default);
    Task<PaymentResult> RefundAsync(string captureId, CancellationToken ct = default);

    /// <summary>For the admin's "Test PayPal" button: a sentence that says what works.</summary>
    Task<string> CheckConnectionAsync(CancellationToken ct = default);
}
