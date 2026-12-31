namespace AiShop.Models;

public enum OrderStatus
{
    Pending = 0,
    Processing = 1,
    Shipped = 2,
    Delivered = 3,
    Cancelled = 4
}

public class Order
{
    public int Id { get; set; }

    /// <summary>Unique id generated when the checkout page is opened.
    /// A unique index on it guarantees that a double click / refresh can never create a second order.</summary>
    public Guid CheckoutId { get; set; }

    public int UserId { get; set; }
    public User? User { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public OrderStatus Status { get; set; } = OrderStatus.Pending;

    public decimal Total { get; set; }

    /// <summary>"Paid" for created orders (failed payments never create an order), "Refunded" after a cancellation.</summary>
    public string PaymentStatus { get; set; } = "Paid";

    /// <summary>"Card" or "PayPal".</summary>
    public string PaymentMethod { get; set; } = "Card";

    /// <summary>Transaction id given by the payment provider (needed for a PayPal refund). Never a card number.</summary>
    public string? PaymentReference { get; set; }

    public string ShippingName { get; set; } = "";
    public string ShippingAddress { get; set; } = "";

    public List<OrderItem> Items { get; set; } = new();
}

public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order? Order { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    /// <summary>Snapshot of the name at purchase time, so history stays correct after edits/removal.</summary>
    public string ProductName { get; set; } = "";
    public decimal OriginalUnitPrice { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
}
