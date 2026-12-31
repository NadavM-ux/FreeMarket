using System.ComponentModel.DataAnnotations;
using AiShop.Models;

namespace AiShop.ViewModels;

/// <summary>The review form.</summary>
public class ReviewInput
{
    public int ProductId { get; set; }

    [Required(ErrorMessage = "Choose 1 to 5 stars.")]
    [Range(1, 5, ErrorMessage = "Choose 1 to 5 stars.")]
    public int? Rating { get; set; }

    [StringLength(Review.MaxComment, ErrorMessage = "A review can have up to 1,000 characters.")]
    public string? Comment { get; set; }
}

public record ReviewViewModel(int Id, string Author, int Rating, string Comment, DateTime CreatedAt, bool IsMine);

/// <summary>The reviews part of the product page.</summary>
public class ReviewsViewModel
{
    public int ProductId { get; set; }
    public List<ReviewViewModel> Reviews { get; set; } = new();
    public double Average => Reviews.Count == 0 ? 0 : Math.Round(Reviews.Average(r => r.Rating), 1);
    /// <summary>The visitor is a customer who bought the product.</summary>
    public bool CanReview { get; set; }
    public bool HasReviewed { get; set; }
    public ReviewInput Input { get; set; } = new();
}
