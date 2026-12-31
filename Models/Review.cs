namespace AiShop.Models;

/// <summary>A customer's opinion on a product they bought. One per customer and product (unique index).</summary>
public class Review
{
    public const int MaxComment = 1000;

    public int Id { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public int UserId { get; set; }
    public User? User { get; set; }

    /// <summary>1 to 5 stars (DB check constraint).</summary>
    public int Rating { get; set; }

    /// <summary>What the customer wrote. It may be empty: stars alone are a review too.</summary>
    public string Comment { get; set; } = "";

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
