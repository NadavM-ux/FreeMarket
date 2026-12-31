namespace AiShop.Services;

/// <summary>Bound from the "PayPal" section of appsettings.json / user-secrets. The secret never leaves the server.</summary>
public class PayPalOptions
{
    /// <summary>PayPal's SANDBOX API (play money). The live API is refused on purpose, see <see cref="EnsureSandbox"/>.</summary>
    public string BaseUrl { get; set; } = "https://api-m.sandbox.paypal.com/";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    public string Currency { get; set; } = "ILS";
    public int TimeoutSeconds { get; set; } = 20;

    /// <summary>With keys the shop talks to the real PayPal sandbox; without them it uses the built-in demo wallet.</summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);

    /// <summary>Only PayPal's sandbox host (or this computer, for tests) is allowed, so this shop can never move real money.</summary>
    public static bool IsSandboxUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        (uri.IsLoopback || (uri.Scheme == Uri.UriSchemeHttps &&
                            (uri.Host == "sandbox.paypal.com" || uri.Host.EndsWith(".sandbox.paypal.com"))));

    public void EnsureSandbox()
    {
        if (!IsSandboxUrl(BaseUrl))
            throw new InvalidOperationException(
                $"PayPal:BaseUrl is \"{BaseUrl}\". This student project works only with the PayPal sandbox (https://api-m.sandbox.paypal.com/).");
    }
}
