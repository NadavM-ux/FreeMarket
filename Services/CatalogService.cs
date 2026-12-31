using System.Text.RegularExpressions;
using AiShop.Data;
using AiShop.Models;
using AiShop.ViewModels;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace AiShop.Services;

/// <summary>Read-only catalog queries shared by the gallery, home page and AI assistant.
/// Every query here returns ONLY visible products (not hidden, not deleted).</summary>
public class CatalogService
{
    private readonly ShopDbContext _db;
    private readonly ProductImages _images;
    public CatalogService(ShopDbContext db, ProductImages images)
    {
        _db = db;
        _images = images;
    }

    public IQueryable<Product> Visible() => _db.Products.Where(p => !p.IsHidden && !p.IsDeleted);

    /// <summary>The categories in the top menu (the first seven, in the order they were created).</summary>
    public Task<List<Category>> MenuCategoriesAsync() =>
        _db.Categories.AsNoTracking().Where(c => c.Products.Any(p => !p.IsHidden && !p.IsDeleted))      // no empty shelves
            .OrderBy(c => c.Id).Take(7).ToListAsync();

    /// <summary>Projects products to cards inside SQL (effective price + popularity are computed by the database).</summary>
    public IQueryable<ProductCardViewModel> Cards(IQueryable<Product> source)
    {
        var now = DateTime.Now;
        return source.Select(p => new ProductCardViewModel
        {
            Id = p.Id,
            Name = p.Name,
            Description = p.Description,
            ImageUrl = p.ImageUrl,
            CategoryId = p.CategoryId,
            CategoryName = p.Category!.Name,
            Price = p.Price,
            StockQuantity = p.StockQuantity,
            DiscountActive = p.DiscountPercent != null && p.DiscountStart <= now && p.DiscountEnd >= now,
            DiscountPercent = p.DiscountPercent,
            DiscountEnd = p.DiscountEnd,
            EffectivePrice = p.DiscountPercent != null && p.DiscountStart <= now && p.DiscountEnd >= now
                ? Math.Round(p.Price * (100 - p.DiscountPercent.Value) / 100m, 2)
                : p.Price,
            // Popularity = units sold in orders with a successful (simulated) payment, any delivery status.
            UnitsSold = p.OrderItems.Where(oi => oi.Order!.PaymentStatus == "Paid").Sum(oi => (int?)oi.Quantity) ?? 0
        });
    }

    /// <summary>Everything the product list needs (home page and store): the products, the categories and the sort options.</summary>
    public async Task<ProductListViewModel> ListAsync(ProductFilter filter)
    {
        var vm = new ProductListViewModel
        {
            Filter = filter,
            Products = await SearchAsync(filter),
            Categories = await _db.Categories
                .Where(c => c.Id == filter.CategoryId || c.Products.Any(p => !p.IsHidden && !p.IsDeleted)).OrderBy(c => c.Name)
                .Select(c => new SelectListItem(c.Name, c.Id.ToString(), c.Id == filter.CategoryId)).ToListAsync(),
            SortOptions = new()
            {
                new("Featured", ""),
                new("Price: low to high", "price_asc"),
                new("Price: high to low", "price_desc"),
                new("Most popular", "popular"),
                new("Newest", "newest")
            }
        };
        if (filter.CategoryId is int categoryId) vm.Category = await _db.Categories.FindAsync(categoryId);
        vm.ProductCount = vm.Products.Count;
        foreach (var o in vm.SortOptions) o.Selected = o.Value == (filter.Sort ?? "");
        return vm;
    }

    public async Task<List<ProductCardViewModel>> SearchAsync(ProductFilter f)
    {
        var q = Visible();

        if (!string.IsNullOrWhiteSpace(f.Q))
        {
            // Full or partial match on name, category, description or specifications (keyword search).
            foreach (var word in f.Q.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(6))
            {
                var w = word;
                q = q.Where(p => p.Name.Contains(w) || p.Category!.Name.Contains(w)
                              || p.Description.Contains(w) || p.Specifications.Contains(w));
            }
        }
        if (f.CategoryId is int cid) q = q.Where(p => p.CategoryId == cid);
        if (f.InStockOnly) q = q.Where(p => p.StockQuantity > 0);

        var cards = Cards(q);
        if (f.OnSaleOnly) cards = cards.Where(c => c.DiscountActive);
        if (f.MinPrice is decimal min) cards = cards.Where(c => c.EffectivePrice >= min);
        if (f.MaxPrice is decimal max) cards = cards.Where(c => c.EffectivePrice <= max);

        cards = f.Sort switch
        {
            "price_asc" => cards.OrderBy(c => c.EffectivePrice).ThenBy(c => c.Name),
            "price_desc" => cards.OrderByDescending(c => c.EffectivePrice).ThenBy(c => c.Name),
            "popular" => cards.OrderByDescending(c => c.UnitsSold).ThenBy(c => c.Name),
            "newest" => cards.OrderByDescending(c => c.Id),
            _ => cards.OrderByDescending(c => c.StockQuantity > 0).ThenByDescending(c => c.UnitsSold).ThenBy(c => c.Name)
        };
        var list = await cards.ToListAsync();
        if (f.Sort is "price_asc" or "price_desc" or "popular" or "newest") return list;

        // "Featured": in stock first, then products with a real photo, and the categories take turns: the best seller of
        // each category, then the second one of each, and so on. Which products have a photo is known from the files,
        // not from a column, so this step happens here and not in SQL.
        int Group(ProductCardViewModel c) => (c.InStock ? 0 : 2) + (_images.HasPhoto(c.ImageUrl) ? 0 : 1);
        return list.GroupBy(c => (Group: Group(c), c.CategoryId))
            .SelectMany(g => g.Select((card, turn) => (card, g.Key.Group, turn)))
            .OrderBy(x => x.Group).ThenBy(x => x.turn).ThenBy(x => x.card.CategoryId)
            .Select(x => x.card).ToList();
    }

    // ---------------- AI support ----------------

    /// <summary>
    /// Retrieves the database products for a question, most relevant first (simple keyword scoring:
    /// category match, product-name words, words found in the description / specifications).
    /// Only the top <paramref name="max"/> products are sent to the AI, so a small catalog is sent
    /// completely (nothing relevant can be missed) and a big catalog is cut to the best matches.
    /// Hidden / removed products are never included.
    /// </summary>
    public async Task<List<AiProductInfo>> GetRelevantForAiAsync(string question, int max = 60)
    {
        var all = await Visible().Include(p => p.Category).AsNoTracking().ToListAsync();
        var now = DateTime.Now;
        var text = question.ToLowerInvariant();
        var words = Tokenize(text).ToHashSet();

        int Score(Product p)
        {
            int score = 0;
            var category = p.Category!.Name.ToLowerInvariant();
            if (text.Contains(category) || text.Contains(Singular(category))) score += 5;
            score += 3 * Tokenize(p.Name.ToLowerInvariant()).Count(words.Contains);
            var details = (p.Specifications + " " + p.Description).ToLowerInvariant();
            score += Math.Min(5, words.Count(w => w.Length >= 4 && details.Contains(w)));
            if (p.StockQuantity > 0) score += 1;
            return score;
        }

        return all
            .Select(p => (Product: p, Score: Score(p)))
            .OrderByDescending(x => x.Score).ThenBy(x => x.Product.Name)
            .Take(max)
            .Select(x => new AiProductInfo(
                x.Product.Id, x.Product.Name, x.Product.Category!.Name,
                Pricing.EffectivePrice(x.Product, now), x.Product.StockQuantity,
                x.Product.Specifications, x.Product.Description, x.Product.Price))
            .ToList();
    }

    /// <summary>Words that appear in many product names, so they cannot identify one product on their own.</summary>
    private static readonly HashSet<string> GenericNameWords = new()
    {
        "pro", "ultra", "max", "plus", "mini", "air", "lite", "slim", "go", "wireless", "headphones", "earbuds", "buds",
        "laptop", "book", "phone", "smartphone", "watch", "tablet", "tab", "keyboard", "mouse", "charger", "bank", "power",
        "portable", "mechanical", "galaxy", "usb", "ssd", "gen", "series", "gps", "the", "and", "with", "for",
        "gaming", "monitor", "oled", "router", "adapter", "glass", "tempered", "apple", "black", "burgundy",
        "5g", "4g", "4k", "gb", "tb", "mah"
    };

    /// <summary>
    /// True when the customer's own message names this product. The brand alone ("Sony", "Razer") or generic
    /// words ("headphones", "Pro", "Galaxy") are not enough. One of these is needed:
    ///   1. the model code, whole or its ending: "12R", "S24", "1000XM5" or just "XM5";
    ///   2. two words of the name, one of them distinctive: "Razer Blade", "Pixel 9", "AirPods Pro";
    ///   3. the brand together with a model number: "Anker 737".
    /// </summary>
    public static bool MentionsProduct(string message, string productName)
    {
        var said = NameWords(message).ToHashSet();
        var name = NameWords(productName).Distinct().ToList();
        if (name.Count == 0) return false;
        var brand = name[0];
        var matched = name.Where(said.Contains).ToList();

        static bool IsCode(string w) => w.Length >= 2 && w.Any(char.IsDigit) && w.Any(char.IsLetter) && !GenericNameWords.Contains(w);
        bool IsDistinctive(string w) => w != brand && w.Length >= 3 && w.Any(char.IsLetter) && !GenericNameWords.Contains(w);
        bool IsModelNumber(string w) => w.Length >= 3 && w.All(char.IsDigit) && w is not ("128" or "256" or "512");    // not a size

        bool codeNamed = name.Where(IsCode).Any(code =>
            said.Contains(code) || said.Any(w => w.Length >= 3 && IsCode(w) && code.EndsWith(w)));
        bool twoWords = matched.Count >= 2 && matched.Any(IsDistinctive);
        bool brandAndNumber = matched.Contains(brand) && matched.Any(IsModelNumber);
        return codeNamed || twoWords || brandAndNumber;
    }

    private static IEnumerable<string> NameWords(string text) =>
        Regex.Split(text.ToLowerInvariant(), @"[^\p{L}\p{N}]+").Where(w => w.Length > 0);

    private static readonly Regex MoneyInText = new(
        @"(?:₪|\bNIS|\bILS)\s?(?<a>\d[\d,]*(?:\.\d+)?)|(?<a>\d[\d,]*(?:\.\d+)?)\s?(?:₪|NIS\b|ILS\b|shekels?\b|ש""ח)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Fact-check for the AI's free text: returns every amount of money in <paramref name="reply"/> that the
    /// server cannot explain. Explained amounts are: a price in our catalog (current price, original price or the
    /// saving between them), a number the customer wrote themselves (their budget), and simple arithmetic on the
    /// products the answer is about (their total, the difference between two of them, what is left of the budget).
    /// </summary>
    public static List<decimal> UnverifiedPrices(string reply, IReadOnlyList<AiProductInfo> catalog, string customerMessage,
        IEnumerable<int> answeredProductIds)
    {
        var known = new List<decimal>();
        foreach (var p in catalog)
        {
            known.Add(p.Price);
            known.Add(p.OriginalPrice);
            known.Add(p.OriginalPrice - p.Price);
        }
        var said = new List<decimal>();
        foreach (Match m in Regex.Matches(customerMessage, @"\d[\d,]*(?:\.\d+)?"))
            if (TryParseAmount(m.Value, out var number)) said.Add(number);
        known.AddRange(said);

        var answered = catalog.Where(p => answeredProductIds.Contains(p.Id)).Select(p => p.Price).ToList();
        known.Add(answered.Sum());
        foreach (var a in answered)
        {
            known.AddRange(answered.Select(b => Math.Abs(a - b)));
            known.AddRange(said.Select(n => Math.Abs(n - a)));
        }

        var unverified = new List<decimal>();
        foreach (Match m in MoneyInText.Matches(reply))
            if (TryParseAmount(m.Groups["a"].Value, out var amount) && !known.Any(k => Math.Abs(k - amount) < 1m))
                unverified.Add(amount);                       // (less than ₪1 apart = the same price, rounded)
        return unverified.Distinct().ToList();
    }

    private static bool TryParseAmount(string text, out decimal amount) =>
        decimal.TryParse(text.Replace(",", ""), System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out amount);

    private static IEnumerable<string> Tokenize(string lowerText) =>
        Regex.Split(lowerText, @"[^\p{L}\p{N}]+").Where(w => w.Length >= 3 || (w.Length == 2 && w.Any(char.IsDigit)));

    /// <summary>"laptops" -> "laptop", "smartwatches" -> "smartwatch", "accessories" -> "accessory".</summary>
    private static string Singular(string plural) =>
        plural.EndsWith("ies") ? plural[..^3] + "y"
        : plural.EndsWith("ches") || plural.EndsWith("shes") || plural.EndsWith("xes") ? plural[..^2]
        : plural.TrimEnd('s');

    private static readonly Regex BudgetRegex = new(
        @"(?<![\p{L}\p{N}])(under|below|less than|cheaper than|up to|max(imum)?( of)?|at most|no more than|budget( of| is)?|for|עד|פחות מ|מתחת ל|ב)[\s:\-]*" +
        @"(?<c1>₪|\$|nis\b|ils\b)?\s*(?<n>\d[\d,]*(\.\d+)?)\s*(?<k>k\b)?\s*(?<c2>₪|\$|nis\b|ils\b|shekels?\b|sheqels?\b|ש""ח|ש״ח|שח|שקל)?\s*(?<next>[\p{L}""″']+)?",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Extracts a budget in shekels from the customer's message: "under ₪3,500", "below 3000 shekels",
    /// "up to 5k", "עד 2000 ש״ח". A number counts as a budget only when it has a currency marker, or when it
    /// follows a limit word, is at least 50 and is not a measurement or a count
    /// ("under 1.5 kg", "at most 3 laptops", "Pro Max 256 GB" are NOT budgets).
    /// </summary>
    public static decimal? ParseBudget(string question)
    {
        decimal? plain = null;
        foreach (Match m in BudgetRegex.Matches(question))
        {
            if (!decimal.TryParse(m.Groups["n"].Value.Replace(",", ""), System.Globalization.NumberStyles.Number,
                    System.Globalization.CultureInfo.InvariantCulture, out var value) || value <= 0) continue;
            if (m.Groups["k"].Success) value *= 1000;

            bool hasCurrency = m.Groups["c1"].Success || m.Groups["c2"].Success;
            if (hasCurrency) return value;                       // an explicit amount of money always wins

            var keyword = m.Groups[1].Value.ToLowerInvariant();
            bool weakKeyword = keyword is "for" or "ב";          // "for 3000" only counts with a currency marker
            bool followedByWord = m.Groups["next"].Success && !NotUnits.Contains(m.Groups["next"].Value.ToLowerInvariant());
            if (!weakKeyword && !followedByWord && value >= 50) plain ??= value;
        }
        return plain;
    }

    /// <summary>Words that may follow a budget number without turning it into a measurement ("under 3500 with 16 GB").</summary>
    private static readonly HashSet<string> NotUnits = new()
    {
        "with", "and", "or", "that", "which", "who", "for", "please", "but", "in", "to", "max", "maximum", "total", "budget", "is", "has", "having",
        "עם", "או", "בבקשה", "כולל"
    };

    public static List<KeyValuePair<string, string>> ParseSpecs(string specs) =>
        specs.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line =>
            {
                var i = line.IndexOf(':');
                return i > 0
                    ? new KeyValuePair<string, string>(line[..i].Trim(), line[(i + 1)..].Trim())
                    : new KeyValuePair<string, string>("", line);
            }).ToList();
}
