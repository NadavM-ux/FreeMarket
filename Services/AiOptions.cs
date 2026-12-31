namespace AiShop.Services;

/// <summary>Bound from the "Ai" section of appsettings.json / user-secrets. The key never leaves the server.</summary>
public class AiOptions
{
    /// <summary>Any OpenAI-compatible endpoint. Default: Google Gemini free tier.
    /// Groq: https://api.groq.com/openai/v1/   Ollama (local): http://localhost:11434/v1/</summary>
    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com/v1beta/openai/";
    /// <summary>The model asked first. "gemini-3.5-flash-lite" is Google's small, fast model: it answers a shop
    /// question in about a second. Fixed ids like this one are retired after some time, which is one reason
    /// for <see cref="FallbackModels"/>.</summary>
    public string Model { get; set; } = "gemini-3.5-flash-lite";
    public string ApiKey { get; set; } = "";
    /// <summary>Models tried, in this order, when <see cref="Model"/> is busy, slow, retired or answers nonsense.</summary>
    public List<string> FallbackModels { get; set; } = new();
    /// <summary>Time limit for one try with one model.</summary>
    public int TimeoutSeconds { get; set; } = 15;
    /// <summary>The longest a customer waits for an answer, all tries together.</summary>
    public int TotalTimeoutSeconds { get; set; } = 40;
    /// <summary>Optional "reasoning_effort" for models that think before answering (low = faster). Empty = not sent.</summary>
    public string ReasoningEffort { get; set; } = "low";
    /// <summary>Local AI services (e.g. Ollama on localhost) do not need an API key.</summary>
    public bool IsLocalEndpoint => Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri) && uri.IsLoopback;

    /// <summary>When true, every AI call fails on purpose (for the defense demo).</summary>
    public bool SimulateFailure { get; set; }
}

/// <summary>Runtime switch an admin can flip from the dashboard to demonstrate an AI outage.</summary>
public class AiFailureSwitch
{
    public volatile bool SimulateFailure;
}

public class AiUnavailableException : Exception
{
    public int StatusCode { get; }
    /// <summary>What the AI provider itself answered (for the admin's connection test and the log, never shown to customers).</summary>
    public string? ProviderDetail { get; }
    /// <summary>True when asking a different model could work (this one is busy, slow, retired or gave an unreadable answer).</summary>
    public bool TryNextModel { get; init; }
    /// <summary>The model that failed.</summary>
    public string? Model { get; set; }
    public AiUnavailableException(string message, int statusCode = 503, Exception? inner = null, string? providerDetail = null)
        : base(message, inner)
    {
        StatusCode = statusCode;
        ProviderDetail = providerDetail;
    }
}
