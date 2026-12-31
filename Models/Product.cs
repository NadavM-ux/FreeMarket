namespace AiShop.Models;

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string ImageUrl { get; set; } = "";

    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    /// <summary>Regular price in Israeli new shekels (ILS). Must be greater than 0 (DB check constraint).</summary>
    public decimal Price { get; set; }

    /// <summary>Units in stock. Never negative (DB check constraint + conditional UPDATE at checkout).</summary>
    public int StockQuantity { get; set; }

    /// <summary>Simple text specifications, one "Key: Value" per line. Used by the AI assistant.</summary>
    public string Specifications { get; set; } = "";

    /// <summary>Hidden products are kept but not shown in the catalog or AI results.</summary>
    public bool IsHidden { get; set; }

    /// <summary>Soft delete: removed products disappear from the shop but old orders keep their link.</summary>
    public bool IsDeleted { get; set; }

    // Discount (optional). Lasts at most 7 days.
    public int? DiscountPercent { get; set; }
    public DateTime? DiscountStart { get; set; }
    public DateTime? DiscountEnd { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public List<OrderItem> OrderItems { get; set; } = new();

    public bool IsVisible => !IsHidden && !IsDeleted;
}
