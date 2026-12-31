using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace AiShop.Services;

/// <summary>
/// The real PayPal SANDBOX (play money), through PayPal's REST API "Orders v2".
/// Every call goes from OUR server to PayPal's server, so the client secret never reaches the browser.
///   POST v1/oauth2/token                          keys  -> access token
///   POST v2/checkout/orders                       opens the payment, answers with the approval link
///   POST v2/checkout/orders/{id}/capture          takes the money after the customer approved
///   POST v2/payments/captures/{id}/refund         gives it back when an order is cancelled
/// The "PayPal-Request-Id" header is PayPal's idempotency key: repeating a capture or a refund with the
/// same key returns the first answer again instead of moving the money twice.
/// </summary>
public class PayPalSandboxGateway : IPayPalGateway
{
    private readonly HttpClient _http;
    private readonly PayPalOptions _options;
    private readonly ILogger<PayPalSandboxGateway> _log;

    public PayPalSandboxGateway(HttpClient http, IOptions<PayPalOptions> options, ILogger<PayPalSandboxGateway> log)
    {
        _http = http;
        _options = options.Value;
        _log = log;
    }

    public bool UsesPayPalApi => true;

    public async Task<PayPalOrder> CreateAsync(decimal amount, Guid checkoutId, string returnUrl, string cancelUrl, CancellationToken ct = default)
    {
        var body = new
        {
            intent = "CAPTURE",
            purchase_units = new[]
            {
                new
                {
                    custom_id = checkoutId.ToString(),
                    description = "FreeMarket order",
                    amount = new { currency_code = _options.Currency, value = amount.ToString("0.00", CultureInfo.InvariantCulture) }
                }
            },
            payment_source = new
            {
                paypal = new
                {
                    experience_context = new
                    {
                        brand_name = "FreeMarket",
                        user_action = "PAY_NOW",               // the button on PayPal's page says "Pay now"
                        shipping_preference = "NO_SHIPPING",   // the address is typed in our own checkout page
                        return_url = returnUrl,
                        cancel_url = cancelUrl
                    }
                }
            }
        };
        var (status, json) = await SendAsync(HttpMethod.Post, "v2/checkout/orders", body, Guid.NewGuid().ToString(), ct);
        using (json)
        {
            if (status is not (HttpStatusCode.OK or HttpStatusCode.Created))
                throw new PayPalUnavailableException($"PayPal could not open the payment ({Issue(json) ?? ((int)status).ToString()}).");

            var id = json.RootElement.GetProperty("id").GetString()!;
            var link = json.RootElement.GetProperty("links").EnumerateArray()
                .Where(l => l.GetProperty("rel").GetString() is "payer-action" or "approve")
                .Select(l => l.GetProperty("href").GetString()).FirstOrDefault();
            // The browser is sent to this address, so it must really be PayPal's sandbox.
            if (!PayPalOptions.IsSandboxUrl(link))
                throw new PayPalUnavailableException("PayPal answered without a valid sandbox approval link.");
            return new PayPalOrder(id, link!);
        }
    }

    public async Task<PaymentResult> CaptureAsync(string payPalOrderId, CancellationToken ct = default)
    {
        var path = $"v2/checkout/orders/{Uri.EscapeDataString(payPalOrderId)}";
        var (status, json) = await SendAsync(HttpMethod.Post, path + "/capture", new { }, "capture-" + payPalOrderId, ct);
        using (json)
        {
            if (status is HttpStatusCode.OK or HttpStatusCode.Created) return ReadCapture(json);

            var issue = Issue(json);
            _log.LogWarning("PayPal capture of {PayPalOrder} was refused: {Status} {Issue}", payPalOrderId, (int)status, issue);
            switch (issue)
            {
                case "ORDER_ALREADY_CAPTURED":
                    // An earlier try did succeed but its answer never reached us: read the result instead of charging again.
                    var (s2, order) = await SendAsync(HttpMethod.Get, path, null, null, ct);
                    using (order)
                    {
                        return s2 == HttpStatusCode.OK
                            ? ReadCapture(order)
                            : throw new PayPalUnavailableException("PayPal did not say whether the payment succeeded.");
                    }
                case "ORDER_NOT_APPROVED" or "PAYER_ACTION_REQUIRED":
                    return new(false, "The PayPal payment was not approved. Nothing was charged.");
                case "INSTRUMENT_DECLINED":
                    return new(false, "PayPal declined the payment method. Nothing was charged. Please choose another way to pay.");
            }
            if ((int)status >= 500 || status == HttpStatusCode.TooManyRequests)
                throw new PayPalUnavailableException($"PayPal answered with an error ({(int)status}).");
            return new(false, $"PayPal refused the payment ({issue ?? ((int)status).ToString()}). Nothing was charged.");
        }
    }

    public async Task<PaymentResult> RefundAsync(string captureId, CancellationToken ct = default)
    {
        // The order was paid with the built-in demo wallet before the keys were added: there is nothing to refund at PayPal.
        if (captureId.StartsWith(PayPalDemoGateway.Prefix)) return new(true, "Refunded (demo).");

        var (status, json) = await SendAsync(HttpMethod.Post, $"v2/payments/captures/{Uri.EscapeDataString(captureId)}/refund",
            new { }, "refund-" + captureId, ct);
        using (json)
        {
            if (status is HttpStatusCode.OK or HttpStatusCode.Created)
                return new(true, "Refunded.", json.RootElement.TryGetProperty("id", out var id) ? id.GetString() : null);
            var issue = Issue(json);
            if (issue == "CAPTURE_FULLY_REFUNDED") return new(true, "Refunded.");
            _log.LogWarning("PayPal refund of {Capture} was refused: {Status} {Issue}", captureId, (int)status, issue);
            return new(false, $"PayPal refused the refund ({issue ?? ((int)status).ToString()}).");
        }
    }

    public async Task<string> CheckConnectionAsync(CancellationToken ct = default)
    {
        await GetTokenAsync(ct);
        return $"PayPal sandbox works: {_http.BaseAddress!.Host} accepted the keys. Payments are in {_options.Currency} with play money.";
    }

    // ---------- helpers ----------

    /// <summary>Exchanges the client id + secret for a short-lived access token (OAuth 2, "client credentials").</summary>
    private async Task<string> GetTokenAsync(CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/oauth2/token")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["grant_type"] = "client_credentials" })
        };
        var keys = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.ClientId}:{_options.ClientSecret}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", keys);

        using var response = await SendOnceAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            throw new PayPalUnavailableException("PayPal refused the shop's sandbox keys (401). Check PayPal:ClientId and PayPal:ClientSecret.");
        if (!response.IsSuccessStatusCode)
            throw new PayPalUnavailableException($"PayPal did not give an access token ({(int)response.StatusCode}).");
        using var json = await ReadJsonAsync(response, ct);
        return json.RootElement.TryGetProperty("access_token", out var t) && t.GetString() is { Length: > 0 } token
            ? token
            : throw new PayPalUnavailableException("PayPal's answer had no access token.");
    }

    private async Task<(HttpStatusCode, JsonDocument)> SendAsync(HttpMethod method, string path, object? body, string? requestId, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await GetTokenAsync(ct));
        request.Headers.Add("Prefer", "return=representation");
        if (requestId != null) request.Headers.Add("PayPal-Request-Id", requestId);
        if (body != null) request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

        using var response = await SendOnceAsync(request, ct);
        return (response.StatusCode, await ReadJsonAsync(response, ct));
    }

    private async Task<HttpResponseMessage> SendOnceAsync(HttpRequestMessage request, CancellationToken ct)
    {
        try { return await _http.SendAsync(request, ct); }
        catch (HttpRequestException ex) { throw new PayPalUnavailableException("PayPal cannot be reached right now.", ex); }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new PayPalUnavailableException("PayPal did not answer in time.", ex);
        }
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var text = await response.Content.ReadAsStringAsync(ct);
        try { return JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text); }
        catch (JsonException) when (!response.IsSuccessStatusCode) { return JsonDocument.Parse("{}"); }
        catch (JsonException ex) { throw new PayPalUnavailableException("PayPal's answer could not be read.", ex); }
    }

    /// <summary>PayPal explains a refusal in details[0].issue, for example INSTRUMENT_DECLINED.</summary>
    private static string? Issue(JsonDocument json)
    {
        if (json.RootElement.TryGetProperty("details", out var details) && details.ValueKind == JsonValueKind.Array
            && details.GetArrayLength() > 0 && details[0].TryGetProperty("issue", out var issue))
            return issue.GetString();
        return json.RootElement.TryGetProperty("name", out var name) ? name.GetString() : null;
    }

    /// <summary>The order can say COMPLETED while the capture inside it was DECLINED, so the capture itself is checked.</summary>
    private static PaymentResult ReadCapture(JsonDocument json)
    {
        if (json.RootElement.TryGetProperty("purchase_units", out var units) && units.GetArrayLength() > 0
            && units[0].TryGetProperty("payments", out var payments)
            && payments.TryGetProperty("captures", out var captures) && captures.GetArrayLength() > 0)
        {
            var capture = captures[0];
            var id = capture.GetProperty("id").GetString();
            return capture.GetProperty("status").GetString() switch
            {
                // PENDING: the customer paid, PayPal still holds the money for the seller (e.g. a currency the seller must accept).
                "COMPLETED" or "PENDING" => new(true, "PayPal payment approved.", id),
                var s => new(false, $"PayPal did not complete the payment ({s}). Nothing was charged.")
            };
        }
        throw new PayPalUnavailableException("PayPal's answer did not say whether the payment succeeded.");
    }
}
