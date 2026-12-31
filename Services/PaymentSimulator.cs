namespace AiShop.Services;

/// <summary>Answer of a payment provider. <paramref name="Reference"/> is the provider's transaction id.</summary>
public record PaymentResult(bool Approved, string Message, string? Reference = null);

/// <summary>What the customer chose on the checkout page. The card number lives only in memory, for one request.</summary>
public record PaymentRequest(string Method, string? CardDigits = null, string? PayPalOrderId = null)
{
    public const string Card = "Card";
    public const string PayPal = "PayPal";
}

/// <summary>One test card of the sandbox and what it does.</summary>
public record TestCard(string Number, string Brand, string Result, bool Approved, string? Decline = null);

/// <summary>
/// The card sandbox: a simulated card processor with PREDICTABLE results for the project defense.
/// It knows only the test numbers below (the well-known numbers payment companies publish for testing).
/// Any other number is refused, so nobody can pay with - or leak - a real card here.
/// Card numbers are checked in memory; they are never stored or logged.
/// </summary>
public class PaymentSimulator
{
    public static readonly IReadOnlyList<TestCard> TestCards = new TestCard[]
    {
        new("4242424242424242", "Visa", "Approved", true),
        new("5555555555554444", "Mastercard", "Approved", true),
        new("378282246310005", "American Express", "Approved", true),
        new("4000000000000002", "Visa", "Declined", false, "Payment declined by the card issuer (simulated decline)."),
        new("4000000000009995", "Visa", "Insufficient funds", false, "Payment failed: insufficient funds (simulated)."),
        new("4000000000000127", "Visa", "Wrong security code", false, "Payment failed: the security code is wrong (simulated)."),
        new("4000000000000119", "Visa", "Processing error", false, "Payment failed: the card processor had an error, please try again (simulated).")
    };

    public static TestCard? FindTestCard(string digits) => TestCards.FirstOrDefault(c => c.Number == digits);

    /// <summary>American Express: 15 digits and a 4-digit code. The others: 16 digits and a 3-digit code.</summary>
    public static int CvvLength(string digits) => digits.StartsWith("34") || digits.StartsWith("37") ? 4 : 3;

    public PaymentResult Charge(string cardNumberDigits, decimal amount)
    {
        if (amount <= 0) return new(false, "Payment amount must be positive.");
        var card = FindTestCard(cardNumberDigits);
        if (card == null) return new(false, "This shop accepts test cards only. Nothing was charged.");
        if (!card.Approved) return new(false, card.Decline + " No money was charged and no stock was reserved.");
        return new(true, "Payment approved (simulated).", "CARD-" + Guid.NewGuid().ToString("N")[..14].ToUpperInvariant());
    }

    /// <summary>Standard Luhn checksum, used by real card numbers.</summary>
    public static bool PassesLuhn(string digits)
    {
        int sum = 0;
        bool dbl = false;
        for (int i = digits.Length - 1; i >= 0; i--)
        {
            int d = digits[i] - '0';
            if (d < 0 || d > 9) return false;
            if (dbl) { d *= 2; if (d > 9) d -= 9; }
            sum += d;
            dbl = !dbl;
        }
        return sum % 10 == 0;
    }
}
