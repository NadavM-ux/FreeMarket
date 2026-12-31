using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace AiShop.Services;

/// <summary>Product information sent to the AI (taken from the database).</summary>
public record AiProductInfo(int Id, string Name, string Category, decimal Price, int Stock, string Specifications, string Description, decimal OriginalPrice);

public record ChatTurn(string Role, string Content);

/// <summary>The structured answer we ask the AI to return.</summary>
public class AiAnswer
{
    [JsonPropertyName("answer")] public string Answer { get; set; } = "";
    /// <summary>recommend | compare | info | none</summary>
    [JsonPropertyName("mode")] public string Mode { get; set; } = "info";
    [JsonPropertyName("productIds")] public List<int> ProductIds { get; set; } = new();
    /// <summary>Filled by our server, not by the AI: the model that produced this answer.</summary>
    [JsonIgnore] public string? AnsweredBy { get; set; }
}

/// <summary>
/// Server-side client for an external AI API (OpenAI-compatible "chat/completions").
/// The browser NEVER talks to the AI directly: Browser -> ChatController -> this service -> AI API.
/// </summary>
public class AiAssistantService
{
    private readonly HttpClient _http;
    private readonly AiOptions _options;
    private readonly AiFailureSwitch _switch;
    private readonly ILogger<AiAssistantService> _log;

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public AiAssistantService(HttpClient http, IOptionsMonitor<AiOptions> options, AiFailureSwitch sw, ILogger<AiAssistantService> log)
    {
        _http = http;
        _options = options.CurrentValue;   // read per request, so a key added to the configuration is picked up
        _switch = sw;
        _log = log;
    }

    private const string SystemPrompt = """
        You are "Nova", the AI shopping assistant of the online shop FreeMarket.
        Rules you MUST follow:
        - Use ONLY the products in the CATALOG JSON you receive. Never invent products, prices, stock or specifications.
        - Prices are in Israeli new shekels (ILS, symbol ₪) and already include any active discount. Write prices like ₪1,290. Stock is the number of units available.
        - When recommending, suggest AT MOST 3 products, ONLY products with stock > 0, and ONLY products that satisfy
          every stated requirement (category, budget, features). Never recommend a product that contradicts a requirement
          (e.g. over budget, less RAM than asked). If nothing matches, say that no suitable products were found and return an empty list.
        - When comparing products, use their catalog prices and the relevant specifications.
        - If a requested specification is not listed for a product, say explicitly that this information is unavailable. Do not guess.
        - PREVIOUS PURCHASES, when present, are the products this customer already bought. When they ask for something that suits them, use
          these to choose products that go well with them, say in a few words why, and do not recommend a product they already have.
          If they ask for this and there are no previous purchases, say so and ask what they are looking for.
        - You cannot change prices, stock, orders or payments. If asked, politely explain this.
        - Write the answer in the language named in brackets after the customer question. Product names stay as they are in the catalog.
        - Keep the answer short (max ~120 words), friendly and factual.
        Respond ONLY with a JSON object, no markdown, in this exact shape:
        {"answer": "<text for the customer>", "mode": "recommend" | "compare" | "info" | "none", "productIds": [<ids of the products you recommend, compare or talk about>]}
        """;

    public async Task<AiAnswer> AskAsync(string question, IReadOnlyList<AiProductInfo> catalog,
        IReadOnlyList<ChatTurn> history, IReadOnlyList<string> purchases, CancellationToken ct = default)
    {
        if (_options.SimulateFailure || _switch.SimulateFailure)
            throw new AiUnavailableException("The AI service is unavailable (simulated failure for the demo).", 503);
        if (string.IsNullOrWhiteSpace(_options.ApiKey) && !_options.IsLocalEndpoint)
            throw new AiUnavailableException("The AI service is not configured (missing API key on the server).", 503);

        var catalogJson = JsonSerializer.Serialize(catalog.Select(p => new
        {
            id = p.Id, name = p.Name, category = p.Category, price = p.Price, stock = p.Stock,
            specifications = p.Specifications, description = Truncate(p.Description, 220)
        }));

        var messages = new List<object> { new { role = "system", content = SystemPrompt } };
        foreach (var turn in history)
            messages.Add(new { role = turn.Role == "user" ? "user" : "assistant", content = turn.Content });
        // The answer language is decided here, by our server, from the letters the customer typed.
        // (Left to itself, a small model sees "shekels" and an Israeli shop and answers an English question in Hebrew.)
        messages.Add(new
        {
            role = "user",
            content = $"CATALOG:\n{catalogJson}\n\nPREVIOUS PURCHASES:\n{(purchases.Count == 0 ? "none" : string.Join("\n", purchases))}\n\nCUSTOMER QUESTION:\n{question}\n\n(Write the answer in {AnswerLanguage(question)}.)"
        });

        // The main model first. If it is busy, slow, retired or answers nonsense, the same question goes to the
        // next model in Ai:FallbackModels, and at the end once more to the main one: a busy moment is often short.
        var models = new[] { _options.Model }.Concat(_options.FallbackModels ?? new List<string>())
            .Where(m => !string.IsNullOrWhiteSpace(m)).Distinct().Append(_options.Model).ToList();
        var waited = Stopwatch.StartNew();
        AiUnavailableException? failure = null;
        foreach (var model in models)
        {
            double left = _options.TotalTimeoutSeconds - waited.Elapsed.TotalSeconds;
            if (failure != null)
            {
                if (left < 5) break;   // the customer has waited long enough
                _log.LogWarning("AI model {Failed} failed ({Reason}). Trying {Next}.", failure.Model, failure.Message, model);
            }
            try
            {
                var answer = await AskModelAsync(model, messages, Math.Min(_options.TimeoutSeconds, left), ct);
                answer.AnsweredBy = model;
                return answer;
            }
            catch (AiUnavailableException ex) when (ex.TryNextModel)
            {
                failure = ex;
            }
        }
        throw failure!;
    }

    /// <summary>The language of the answer, from the alphabet of the question: Hebrew, Arabic or Russian letters
    /// mean that language; anything else gets English.</summary>
    public static string AnswerLanguage(string question)
    {
        if (question.Any(c => c is >= '\u0590' and <= '\u05FF')) return "Hebrew";
        if (question.Any(c => c is >= '\u0600' and <= '\u06FF')) return "Arabic";
        if (question.Any(c => c is >= '\u0400' and <= '\u04FF')) return "Russian";
        return "English";
    }

    /// <summary>Asks one model. Throws <see cref="AiUnavailableException"/> when it gives no usable answer.</summary>
    private async Task<AiAnswer> AskModelAsync(string model, List<object> messages, double timeoutSeconds, CancellationToken ct)
    {
        try
        {
            // First try with the optional settings (JSON mode, low reasoning effort). Not every provider or model
            // accepts them: if the provider answers 400 "bad request", the same question is sent once more without them.
            var (status, raw) = await SendAsync(model, messages, withOptionalSettings: true, timeoutSeconds, ct);
            if (status == 400)
            {
                _log.LogInformation("AI API refused the optional settings (400). Retrying with the basic request.");
                (status, raw) = await SendAsync(model, messages, withOptionalSettings: false, timeoutSeconds, ct);
            }
            if (status is < 200 or > 299)
            {
                var detail = ProviderError(raw);
                _log.LogWarning("AI API returned {Status} for model {Model}: {Detail}", status, model, detail);
                var msg = status switch
                {
                    429 => "The AI service is busy (rate limit reached). Please try again in a minute.",
                    503 or 529 => "The AI service is busy right now. Please try again in a minute.",
                    401 or 403 => "The AI service refused our request (the shop's AI settings need attention).",
                    _ => $"The AI service returned an error ({status})."
                };
                // Another model can help when this one is busy (429, 503), broken (5xx) or does not exist (404).
                // It cannot help with a wrong key (401, 403) or a request the provider does not accept (400).
                bool tryNext = status is 404 or 408 or 429 or >= 500;
                throw new AiUnavailableException(msg, 502, providerDetail: $"HTTP {status}: {detail}") { TryNextModel = tryNext };
            }
            return ParseAnswer(raw);
        }
        catch (AiUnavailableException ex)
        {
            ex.Model = model;
            throw;
        }
    }

    /// <summary>One HTTPS call from OUR server to the AI provider. Returns the provider's status code and body.</summary>
    private async Task<(int Status, string Body)> SendAsync(string model, List<object> messages, bool withOptionalSettings,
        double timeoutSeconds, CancellationToken ct)
    {
        var body = new Dictionary<string, object>
        {
            ["model"] = model,
            ["messages"] = messages,
            ["temperature"] = 0.2
        };
        if (withOptionalSettings)
        {
            body["response_format"] = new { type = "json_object" };
            if (!string.IsNullOrWhiteSpace(_options.ReasoningEffort))
                body["reasoning_effort"] = _options.ReasoningEffort;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        if (!string.IsNullOrWhiteSpace(_options.ApiKey))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);   // the key is sent here and nowhere else

        // Each try has its own time limit; "ct" is cancelled when the customer closes the page.
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, timeoutSeconds)));
        try
        {
            using var response = await _http.SendAsync(request, limit.Token);
            return ((int)response.StatusCode, await response.Content.ReadAsStringAsync(limit.Token));
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new AiUnavailableException("The AI service did not answer in time (timeout). Please try again.", 504, ex)
                { TryNextModel = true };
        }
        catch (HttpRequestException ex)
        {
            _log.LogWarning(ex, "AI endpoint unreachable");
            throw new AiUnavailableException("The AI service is currently unreachable. You can keep shopping normally.", 503, ex,
                providerDetail: ex.Message);
        }
    }

    /// <summary>The provider's own error text (OpenAI format: {"error": {"message": "..."}}), shortened, with our key masked.</summary>
    private string ProviderError(string raw)
    {
        string text = raw;
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement.ValueKind == JsonValueKind.Array && doc.RootElement.GetArrayLength() > 0
                ? doc.RootElement[0] : doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("error", out var error))
                text = error.ValueKind == JsonValueKind.Object && error.TryGetProperty("message", out var m)
                    ? m.GetString() ?? raw : error.ToString();
        }
        catch (JsonException) { /* not JSON: keep the raw text */ }

        if (!string.IsNullOrWhiteSpace(_options.ApiKey)) text = text.Replace(_options.ApiKey, "***");
        return Truncate(text.Trim(), 300);
    }

    private AiAnswer ParseAnswer(string raw)
    {
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var content = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "";
            content = StripCodeFence(content);
            var answer = JsonSerializer.Deserialize<AiAnswer>(content, Json);
            if (answer == null || string.IsNullOrWhiteSpace(answer.Answer))
                throw new JsonException("empty answer");
            answer.ProductIds ??= new();
            return answer;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
        {
            _log.LogWarning(ex, "Could not parse AI response: {Raw}", Truncate(raw, 500));
            throw new AiUnavailableException("The AI service returned an answer we could not understand. Please rephrase your question.", 502, ex)
                { TryNextModel = true };
        }
    }

    private static string StripCodeFence(string s)
    {
        s = s.Trim();
        if (s.StartsWith("```"))
        {
            var firstNewLine = s.IndexOf('\n');
            if (firstNewLine > 0) s = s[(firstNewLine + 1)..];
            if (s.EndsWith("```")) s = s[..^3];
        }
        var start = s.IndexOf('{');
        var end = s.LastIndexOf('}');
        return start >= 0 && end > start ? s[start..(end + 1)] : s;
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max] + "…";
}
