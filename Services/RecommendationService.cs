using AiShop.Data;
using AiShop.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace AiShop.Services;

/// <summary>
/// Personal recommendations from the customer's own paid orders. Two signals, both read from the database:
///   1. what other customers bought who also bought one of this customer's products (the strong one);
///   2. other products from the categories this customer buys from.
/// Products the customer already has, and products that are hidden or out of stock, are left out.
/// </summary>
public class RecommendationService
{
    private readonly ShopDbContext _db;
    private readonly CatalogService _catalog;
    private readonly ProductImages _images;
    public RecommendationService(ShopDbContext db, CatalogService catalog, ProductImages images)
    {
        _images = images;
        _db = db;
        _catalog = catalog;
    }

    private IQueryable<Models.OrderItem> Paid => _db.OrderItems.Where(i => i.Order!.PaymentStatus == "Paid");

    /// <summary>Names of the products a customer bought, newest first. The assistant gets these, and nothing else about the customer.</summary>
    public async Task<List<string>> PurchasesAsync(int userId, int max = 10) =>
        (await Paid.Where(i => i.Order!.UserId == userId).OrderByDescending(i => i.Order!.CreatedAt)
            .Select(i => i.ProductName).ToListAsync()).Distinct().Take(max).ToList();

    public async Task<List<ProductCardViewModel>> ForCustomerAsync(int userId, int max = 4)
    {
        var bought = await Paid.Where(i => i.Order!.UserId == userId).OrderByDescending(i => i.Order!.CreatedAt)
            .Select(i => new { i.ProductId, i.Product!.Name, i.Product.CategoryId }).ToListAsync();
        if (bought.Count == 0) return new();                      // no orders yet: nothing personal to say
        var mine = bought.Select(b => b.ProductId).Distinct().ToList();

        // Pairs (another product, one of mine) that the same other customer bought
        var pairs = await (from other in Paid
                           join shared in Paid on other.Order!.UserId equals shared.Order!.UserId
                           where other.Order!.UserId != userId && !mine.Contains(other.ProductId) && mine.Contains(shared.ProductId)
                           select new { other.ProductId, SharedId = shared.ProductId, other.Order!.UserId }).Distinct().ToListAsync();
        var together = pairs.ToLookup(p => p.ProductId);

        var cards = await _catalog.Cards(_catalog.Visible().Where(p => p.StockQuantity > 0 && !mine.Contains(p.Id))).ToListAsync();
        var picks = new List<(ProductCardViewModel Card, int Score)>();
        foreach (var card in cards)
        {
            int buyers = together[card.Id].Select(p => p.UserId).Distinct().Count();
            var sameCategory = bought.FirstOrDefault(b => b.CategoryId == card.CategoryId);
            if (buyers == 0 && sameCategory == null) continue;    // no link to this customer's orders
            card.Reason = buyers > 0
                ? $"Also bought by customers with {ShortName(bought.First(b => together[card.Id].Any(p => p.SharedId == b.ProductId)).Name)}"
                : $"Because you bought {ShortName(sameCategory!.Name)}";
            picks.Add((card, 3 * buyers + (sameCategory != null ? 1 : 0)));
        }

        // The best ones first (on equal points: a product with a real photo, then the best seller),
        // and at most two of a category, so the row is not four of the same thing.
        var taken = new Dictionary<int, int>();
        return picks.OrderByDescending(p => p.Score).ThenByDescending(p => _images.HasPhoto(p.Card.ImageUrl))
            .ThenByDescending(p => p.Card.UnitsSold).ThenBy(p => p.Card.Name).Select(p => p.Card)
            .Where(c => (taken[c.CategoryId] = taken.GetValueOrDefault(c.CategoryId) + 1) <= 2)
            .Take(max).ToList();
    }

    /// <summary>"Apple AirPods Pro 2 (USB-C)" becomes "Apple AirPods Pro 2": the details in brackets are not needed in a reason.</summary>
    private static string ShortName(string name) => name.Split(" (")[0];
}
