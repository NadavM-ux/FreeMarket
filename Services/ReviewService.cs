using AiShop.Data;
using AiShop.Models;
using AiShop.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace AiShop.Services;

/// <summary>Reviews by purchasers: only a customer with a paid order of the product can write one.</summary>
public class ReviewService
{
    private readonly ShopDbContext _db;
    public ReviewService(ShopDbContext db) => _db = db;

    /// <summary>True when the customer has the product in a paid order. A cancelled (refunded) order does not count.</summary>
    public Task<bool> HasBoughtAsync(int userId, int productId) =>
        _db.OrderItems.AnyAsync(i => i.ProductId == productId && i.Order!.UserId == userId && i.Order.PaymentStatus == "Paid");

    /// <summary>
    /// The reviews that are shown. The purchase is checked again here, so the review of an order that was
    /// cancelled later disappears (and comes back if the customer buys the product again).
    /// </summary>
    private IQueryable<Review> Shown(int productId) =>
        _db.Reviews.Where(r => r.ProductId == productId && _db.OrderItems.Any(i =>
            i.ProductId == productId && i.Order!.UserId == r.UserId && i.Order.PaymentStatus == "Paid"));

    /// <summary>Everything the product page needs. <paramref name="userId"/> is null for guests and admins.</summary>
    public async Task<ReviewsViewModel> ForProductAsync(int productId, int? userId)
    {
        var rows = await Shown(productId).AsNoTracking().OrderByDescending(r => r.CreatedAt)
            .Select(r => new { r.Id, r.UserId, r.User!.FullName, r.Rating, r.Comment, r.CreatedAt }).ToListAsync();
        var mine = rows.FirstOrDefault(r => r.UserId == userId);
        return new ReviewsViewModel
        {
            ProductId = productId,
            Reviews = rows.Select(r => new ReviewViewModel(r.Id, ShortName(r.FullName), r.Rating, r.Comment, r.CreatedAt, r.UserId == userId)).ToList(),
            CanReview = userId is int id && await HasBoughtAsync(id, productId),
            Input = new ReviewInput { ProductId = productId, Rating = mine?.Rating, Comment = mine?.Comment },
            HasReviewed = mine != null
        };
    }

    /// <summary>Adds the review, or changes the one this customer already wrote. Returns an error message, or null.</summary>
    public async Task<string?> SaveAsync(int userId, int productId, int rating, string comment)
    {
        if (!await HasBoughtAsync(userId, productId))
            return "Only customers who bought this product can review it.";
        var review = await _db.Reviews.FirstOrDefaultAsync(r => r.ProductId == productId && r.UserId == userId);
        if (review == null) _db.Reviews.Add(review = new Review { ProductId = productId, UserId = userId });
        review.Rating = rating;
        review.Comment = comment;
        review.CreatedAt = DateTime.Now;
        try
        {
            await _db.SaveChangesAsync();
            return null;
        }
        catch (DbUpdateException)
        {
            // A double click: the other request saved first, and the unique index refused a second review.
            return "Your review was already saved. Reload the page to change it.";
        }
    }

    /// <summary>A customer deletes their own review; an admin can delete any. Returns false when there is nothing to delete.</summary>
    public async Task<bool> DeleteAsync(int reviewId, int? userId, bool isAdmin) =>
        await _db.Reviews.Where(r => r.Id == reviewId && (isAdmin || r.UserId == userId)).ExecuteDeleteAsync() > 0;

    /// <summary>"Noa Levi" is shown as "Noa L.", so a full name is never published.</summary>
    private static string ShortName(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch { 0 => "Customer", 1 => parts[0], _ => $"{parts[0]} {parts[^1][0]}." };
    }
}
