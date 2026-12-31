using System.ComponentModel.DataAnnotations;
using System.Globalization;
using AiShop.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace AiShop.ViewModels;

/// <summary>A product as shown in the gallery (one card).</summary>
public class ProductCardViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string ImageUrl { get; set; } = "";
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public decimal Price { get; set; }
    public decimal EffectivePrice { get; set; }
    public bool DiscountActive { get; set; }
    public int? DiscountPercent { get; set; }
    public DateTime? DiscountEnd { get; set; }
    public int StockQuantity { get; set; }
    public int UnitsSold { get; set; }
    public bool InStock => StockQuantity > 0;
    /// <summary>Why this product is recommended to this customer. Only set in "Picked for you".</summary>
    public string? Reason { get; set; }
}

/// <summary>Search / filter / sort parameters (bound from the GET query string).</summary>
public class ProductFilter
{
    [StringLength(100)]
    public string? Q { get; set; }
    public int? CategoryId { get; set; }
    [Range(typeof(decimal), "0", "1000000", ErrorMessage = "Minimum price must be between 0 and 1,000,000")]
    public decimal? MinPrice { get; set; }
    [Range(typeof(decimal), "0", "1000000", ErrorMessage = "Maximum price must be between 0 and 1,000,000")]
    public decimal? MaxPrice { get; set; }
    public bool InStockOnly { get; set; }
    public bool OnSaleOnly { get; set; }
    /// <summary>price_asc | price_desc | popular | newest (anything else: featured)</summary>
    public string? Sort { get; set; }

    /// <summary>The values that are set, as a query string for a link. <paramref name="without"/> leaves one or more out.</summary>
    public Dictionary<string, string> Query(params string[] without)
    {
        var all = new Dictionary<string, string?>
        {
            ["q"] = Q, ["categoryId"] = CategoryId?.ToString(),
            ["minPrice"] = MinPrice?.ToString("0.##", CultureInfo.InvariantCulture), ["maxPrice"] = MaxPrice?.ToString("0.##", CultureInfo.InvariantCulture),
            ["inStockOnly"] = InStockOnly ? "true" : null, ["onSaleOnly"] = OnSaleOnly ? "true" : null, ["sort"] = Sort
        };
        return all.Where(x => !string.IsNullOrEmpty(x.Value) && !without.Contains(x.Key)).ToDictionary(x => x.Key, x => x.Value!);
    }
}

public class ProductListViewModel
{
    public ProductFilter Filter { get; set; } = new();
    public List<ProductCardViewModel> Products { get; set; } = new();
    /// <summary>Recommendations from the customer's orders (home page only).</summary>
    public List<ProductCardViewModel> PickedForYou { get; set; } = new();
    public List<SelectListItem> Categories { get; set; } = new();
    public List<SelectListItem> SortOptions { get; set; } = new();
    public int ProductCount { get; set; }
    public string? FilterError { get; set; }
    /// <summary>The chosen category (its name and description become the page heading), or null for the whole shop.</summary>
    public Category? Category { get; set; }
}

public class ProductDetailsViewModel
{
    public ProductCardViewModel Card { get; set; } = new();
    public string Description { get; set; } = "";
    /// <summary>Specifications parsed from "Key: Value" lines.</summary>
    public List<KeyValuePair<string, string>> Specs { get; set; } = new();
    public List<ProductCardViewModel> Related { get; set; } = new();
    public ReviewsViewModel Reviews { get; set; } = new();
}

public static class MoneyText
{
    /// <summary>A price in the shop: ₪5,499 when it is a whole number, ₪1,663.20 when it is not. Cart and checkout always show both digits.</summary>
    public static string Shop(this decimal price) => price.ToString(price % 1 == 0 ? "C0" : "C");
}

/// <summary>Input of the _ProductPicture partial view.</summary>
public record ProductPicture(string? ImageUrl, string Alt = "", bool Lazy = true);
