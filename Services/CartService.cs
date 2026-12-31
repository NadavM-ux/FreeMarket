using System.Text.Json;
using AiShop.Data;
using AiShop.Models;
using AiShop.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace AiShop.Services;

/// <summary>
/// Cart logic. Guests keep their cart in the Session (stored as JSON);
/// logged-in customers keep it in the database (Carts / CartItems tables).
/// On login the guest cart is merged into the database cart.
/// </summary>
public class CartService
{
    public const string SessionKey = "GuestCart";
    public const int MaxQuantityPerLine = 20;

    private readonly ShopDbContext _db;
    private readonly IHttpContextAccessor _http;

    public CartService(ShopDbContext db, IHttpContextAccessor http)
    {
        _db = db;
        _http = http;
    }

    private HttpContext Http => _http.HttpContext!;
    private int? UserId => Http.User.GetUserId();

    // ---------- reading ----------

    /// <summary>Raw (productId, quantity) pairs of the current cart.</summary>
    public async Task<Dictionary<int, int>> GetRawAsync()
    {
        if (UserId is int uid)
        {
            return await _db.CartItems
                .Where(i => i.Cart!.UserId == uid)
                .ToDictionaryAsync(i => i.ProductId, i => i.Quantity);
        }
        return ReadSessionCart();
    }

    public async Task<int> CountAsync() => (await GetRawAsync()).Values.Sum();

    public async Task<CartViewModel> BuildViewModelAsync()
    {
        var raw = await GetRawAsync();
        return await BuildViewModelAsync(raw);
    }

    /// <summary>Builds a priced cart from (productId, qty) pairs using CURRENT database prices and stock.</summary>
    public async Task<CartViewModel> BuildViewModelAsync(Dictionary<int, int> raw)
    {
        var now = DateTime.Now;
        var ids = raw.Keys.ToList();
        var products = await _db.Products.Where(p => ids.Contains(p.Id)).ToListAsync();

        var vm = new CartViewModel();
        foreach (var (productId, qty) in raw)
        {
            var p = products.FirstOrDefault(x => x.Id == productId);
            if (p == null) continue;

            var line = new CartLineViewModel
            {
                ProductId = p.Id,
                Name = p.Name,
                ImageUrl = p.ImageUrl,
                Quantity = qty,
                StockQuantity = p.StockQuantity,
                OriginalUnitPrice = p.Price,
                UnitPrice = Pricing.EffectivePrice(p, now),
                DiscountPercent = Pricing.IsDiscountActive(p, now) ? p.DiscountPercent : null,
                IsAvailable = p.IsVisible && p.StockQuantity > 0
            };
            if (!p.IsVisible) line.Problem = "This product is no longer available.";
            else if (p.StockQuantity == 0) line.Problem = "Out of stock.";
            else if (qty > p.StockQuantity) line.Problem = $"Only {p.StockQuantity} unit(s) left in stock.";
            vm.Lines.Add(line);
        }
        return vm;
    }

    // ---------- writing ----------

    /// <summary>Adds units of a product. Returns an error message, or null on success.</summary>
    public async Task<string?> AddAsync(int productId, int quantity)
    {
        if (Http.User.IsAdmin()) return "Administrator accounts cannot buy products. Please log in as a customer.";
        if (quantity < 1) return "Quantity must be at least 1.";

        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == productId);
        if (product == null || !product.IsVisible) return "This product does not exist or is no longer available.";
        if (product.StockQuantity == 0) return $"\"{product.Name}\" is out of stock.";

        var raw = await GetRawAsync();
        raw.TryGetValue(productId, out var existing);
        var newQty = existing + quantity;
        if (newQty > product.StockQuantity)
            return $"Only {product.StockQuantity} unit(s) of \"{product.Name}\" are in stock (you already have {existing} in your cart).";
        if (newQty > MaxQuantityPerLine)
            return $"You can buy at most {MaxQuantityPerLine} units of one product per order.";

        await SaveLineAsync(productId, newQty);
        return null;
    }

    /// <summary>Sets the quantity of a cart line (0 removes it). Returns an error message or null.</summary>
    public async Task<string?> SetQuantityAsync(int productId, int quantity)
    {
        if (quantity < 0) return "Quantity cannot be negative.";
        if (quantity == 0) { await RemoveAsync(productId); return null; }

        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == productId);
        if (product == null || !product.IsVisible) return "This product is no longer available.";
        if (quantity > product.StockQuantity)
            return $"Only {product.StockQuantity} unit(s) of \"{product.Name}\" are in stock.";
        if (quantity > MaxQuantityPerLine)
            return $"You can buy at most {MaxQuantityPerLine} units of one product per order.";

        var raw = await GetRawAsync();
        if (!raw.ContainsKey(productId)) return "This product is not in your cart.";

        await SaveLineAsync(productId, quantity);
        return null;
    }

    public async Task RemoveAsync(int productId)
    {
        if (UserId is int uid)
        {
            await _db.CartItems.Where(i => i.Cart!.UserId == uid && i.ProductId == productId).ExecuteDeleteAsync();
        }
        else
        {
            var cart = ReadSessionCart();
            cart.Remove(productId);
            WriteSessionCart(cart);
        }
    }

    public async Task ClearAsync()
    {
        if (UserId is int uid)
            await _db.CartItems.Where(i => i.Cart!.UserId == uid).ExecuteDeleteAsync();
        else
            Http.Session.Remove(SessionKey);
    }

    /// <summary>Called right after login: moves the guest (session) cart into the user's DB cart.</summary>
    public async Task MergeGuestCartAsync(int userId)
    {
        var guest = ReadSessionCart();
        if (guest.Count == 0) return;

        var cart = await GetOrCreateDbCartAsync(userId);
        var guestIds = guest.Keys.ToList();
        var products = await _db.Products.Where(p => guestIds.Contains(p.Id)).ToListAsync();
        foreach (var (productId, qty) in guest)
        {
            var p = products.FirstOrDefault(x => x.Id == productId);
            if (p == null || !p.IsVisible || p.StockQuantity == 0) continue;
            var item = cart.Items.FirstOrDefault(i => i.ProductId == productId);
            var newQty = Math.Min((item?.Quantity ?? 0) + qty, Math.Min(p.StockQuantity, MaxQuantityPerLine));
            if (item == null) cart.Items.Add(new CartItem { ProductId = productId, Quantity = newQty });
            else item.Quantity = newQty;
        }
        cart.UpdatedAt = DateTime.Now;
        Http.Session.Remove(SessionKey);      // first, so a repeated login request cannot merge it twice
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // A parallel copy of the same login already merged this cart (unique index) - nothing more to do.
            _db.ChangeTracker.Clear();
        }
    }

    // ---------- helpers ----------

    private async Task SaveLineAsync(int productId, int quantity)
    {
        if (UserId is int uid)
        {
            for (int attempt = 1; ; attempt++)
            {
                var cart = await GetOrCreateDbCartAsync(uid);
                var item = cart.Items.FirstOrDefault(i => i.ProductId == productId);
                if (item == null) cart.Items.Add(new CartItem { ProductId = productId, Quantity = quantity });
                else item.Quantity = quantity;
                cart.UpdatedAt = DateTime.Now;
                try
                {
                    await _db.SaveChangesAsync();
                    return;
                }
                catch (DbUpdateException) when (attempt == 1)
                {
                    // A parallel request created the same cart / line first (unique index). Reload and retry once.
                    _db.ChangeTracker.Clear();
                }
            }
        }
        else
        {
            var cart = ReadSessionCart();
            cart[productId] = quantity;
            WriteSessionCart(cart);
        }
    }

    private async Task<Cart> GetOrCreateDbCartAsync(int userId)
    {
        var cart = await _db.Carts.Include(c => c.Items).FirstOrDefaultAsync(c => c.UserId == userId);
        if (cart == null)
        {
            cart = new Cart { UserId = userId };
            _db.Carts.Add(cart);
        }
        return cart;
    }

    private Dictionary<int, int> ReadSessionCart()
    {
        var json = Http.Session.GetString(SessionKey);
        if (string.IsNullOrEmpty(json)) return new();
        try { return JsonSerializer.Deserialize<Dictionary<int, int>>(json) ?? new(); }
        catch (JsonException) { return new(); }
    }

    private void WriteSessionCart(Dictionary<int, int> cart) =>
        Http.Session.SetString(SessionKey, JsonSerializer.Serialize(cart));
}
