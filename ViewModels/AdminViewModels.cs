using AiShop.Services;
using System.ComponentModel.DataAnnotations;
using AiShop.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace AiShop.ViewModels;

/// <summary>Create / edit product form. Validation rejects invalid prices and negative stock.</summary>
public class ProductFormViewModel : IValidatableObject
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Product name is required")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Name must be 3-100 characters")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Description is required")]
    [StringLength(2000, MinimumLength = 10, ErrorMessage = "Description must be 10-2000 characters")]
    public string Description { get; set; } = "";

    [Required(ErrorMessage = "Please choose a category")]
    [Display(Name = "Category")]
    public int? CategoryId { get; set; }

    [Required(ErrorMessage = "Price is required")]
    [Range(typeof(decimal), "0.01", "100000", ErrorMessage = "Price must be between ₪0.01 and ₪100,000")]
    [DataType(DataType.Currency)]
    public decimal? Price { get; set; }

    [Required(ErrorMessage = "Stock quantity is required")]
    [Range(0, 100000, ErrorMessage = "Stock quantity cannot be negative")]
    [Display(Name = "Stock quantity")]
    public int? StockQuantity { get; set; }

    /// <summary>Stock shown when the edit form was opened. The save goes through only if the stock still has this value,
    /// so units sold while the admin was editing are not overwritten.</summary>
    public int? OriginalStockQuantity { get; set; }

    [Required(ErrorMessage = "Specifications are required (used by the AI assistant)")]
    [StringLength(4000)]
    [Display(Name = "Specifications (one \"Key: Value\" per line)")]
    public string Specifications { get; set; } = "";

    [StringLength(300)]
    [Display(Name = "Image URL")]
    public string? ImageUrl { get; set; }

    [Display(Name = "Or upload an image")]
    public IFormFile? ImageFile { get; set; }

    [Display(Name = "Hidden from catalog")]
    public bool IsHidden { get; set; }

    public List<SelectListItem> Categories { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Price is decimal p && decimal.Round(p, 2) != p)
            yield return new ValidationResult("Price can have at most 2 decimal places", new[] { nameof(Price) });
        if (string.IsNullOrWhiteSpace(ImageUrl) && ImageFile == null && Id == null)
            yield return new ValidationResult("Please provide an image URL or upload an image", new[] { nameof(ImageUrl) });
    }
}

public class DiscountViewModel : IValidatableObject
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public decimal Price { get; set; }

    [Required(ErrorMessage = "Discount percent is required")]
    [Range(1, 90, ErrorMessage = "Discount must be between 1% and 90%")]
    [Display(Name = "Discount (%)")]
    public int? Percent { get; set; }

    [Required(ErrorMessage = "Start date is required")]
    [Display(Name = "Start")]
    public DateTime? Start { get; set; }

    [Required(ErrorMessage = "End date is required")]
    [Display(Name = "End")]
    public DateTime? End { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Start is DateTime s && End is DateTime e)
        {
            if (e <= s)
                yield return new ValidationResult("End date must be after the start date", new[] { nameof(End) });
            else if ((e - s).TotalDays > Services.Pricing.MaxDiscountDays)
                yield return new ValidationResult($"A discount can last at most {Services.Pricing.MaxDiscountDays} days", new[] { nameof(End) });
            if (e < DateTime.Now)
                yield return new ValidationResult("End date cannot be in the past", new[] { nameof(End) });
        }
    }
}

public class RestockViewModel
{
    public int ProductId { get; set; }
    [Required(ErrorMessage = "Please enter how many units arrived")]
    [Range(1, 10000, ErrorMessage = "You can add between 1 and 10,000 units")]
    public int? Amount { get; set; }
}

public class AdminDashboardViewModel
{
    public int VisibleProducts { get; set; }
    public int HiddenProducts { get; set; }
    public int OutOfStock { get; set; }
    public int Customers { get; set; }
    public int Orders { get; set; }
    public int PendingOrders { get; set; }
    public decimal Revenue { get; set; }
    public bool AiFailureSimulated { get; set; }
    public bool AiConfigured { get; set; }
    public string AiModel { get; set; } = "";
    /// <summary>True = PayPal's sandbox API is connected, false = the built-in demo wallet is used.</summary>
    public bool UsesPayPalApi { get; set; }
    public int CardOrders { get; set; }
    public int PayPalOrders { get; set; }
    public List<Product> LowStock { get; set; } = new();
}

public class CustomerRowViewModel
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string? Phone { get; set; }
    public DateTime CreatedAt { get; set; }
    public int OrderCount { get; set; }
    public decimal TotalSpent { get; set; }
}

public class CustomerDetailsViewModel
{
    public User Customer { get; set; } = null!;
    public List<Order> Orders { get; set; } = new();
}

public class OrderListViewModel
{
    public List<Order> Orders { get; set; } = new();
    public OrderStatus? StatusFilter { get; set; }
}

/// <summary>The admin's Email page: mail server and the last emails.</summary>
public record AdminEmailViewModel(bool IsConfigured, string Host, int Port, string OutboxFolder, IReadOnlyList<EmailLogEntry> Recent);
