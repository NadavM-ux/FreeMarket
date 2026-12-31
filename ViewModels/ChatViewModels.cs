namespace AiShop.ViewModels;

/// <summary>JSON sent by the browser: {"message": "Laptop under 3500 shekels with 16 GB RAM"}</summary>
public class ChatRequest
{
    public string? Message { get; set; }
}

/// <summary>Product details shown in the chat. Values come from the DATABASE, never from the AI.</summary>
public class ChatProductDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string ImageUrl { get; set; } = "";
    /// <summary>The real photo, or null when there is only an illustration.</summary>
    public string? PhotoUrl { get; set; }
    /// <summary>The illustration with a transparent background, or null.</summary>
    public string? CutoutUrl { get; set; }
    public decimal Price { get; set; }
    public decimal EffectivePrice { get; set; }
    public int? DiscountPercent { get; set; }
    public int Stock { get; set; }
    public List<string> Specs { get; set; } = new();
    public string Url { get; set; } = "";
}

/// <summary>JSON returned to the browser.</summary>
public class ChatResponse
{
    public string Reply { get; set; } = "";
    public string Mode { get; set; } = "info";
    public List<ChatProductDto> Products { get; set; } = new();
    /// <summary>How many AI-suggested ids were rejected by the server (invalid / hidden / out of stock / over budget).</summary>
    public int IgnoredIds { get; set; }
    public bool CanAddToCart { get; set; }
}
