namespace AiShop.ViewModels;

public class CartLineViewModel
{
    public int ProductId { get; set; }
    public string Name { get; set; } = "";
    public string ImageUrl { get; set; } = "";
    public int Quantity { get; set; }
    public int StockQuantity { get; set; }
    public decimal OriginalUnitPrice { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPerUnit => OriginalUnitPrice - UnitPrice;
    public int? DiscountPercent { get; set; }
    public decimal LineTotal => UnitPrice * Quantity;
    public bool IsAvailable { get; set; }
    /// <summary>Why this line cannot be bought right now (null = OK).</summary>
    public string? Problem { get; set; }
}

public class CartViewModel
{
    public List<CartLineViewModel> Lines { get; set; } = new();
    public decimal Subtotal => Lines.Sum(l => l.OriginalUnitPrice * l.Quantity);
    public decimal TotalDiscount => Lines.Sum(l => l.DiscountPerUnit * l.Quantity);
    public decimal Total => Lines.Sum(l => l.LineTotal);
    public int ItemCount => Lines.Sum(l => l.Quantity);
    public bool HasProblems => Lines.Any(l => l.Problem != null);
}

/// <summary>JSON body for AJAX cart calls (fetch from cart.js / chat.js).</summary>
public class CartAjaxRequest
{
    public int ProductId { get; set; }
    public int Quantity { get; set; } = 1;
}
