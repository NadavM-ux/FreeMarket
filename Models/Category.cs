using System.ComponentModel.DataAnnotations;

namespace AiShop.Models;

public class Category
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Category name is required")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "Category name must be 2-50 characters")]
    public string Name { get; set; } = "";

    [StringLength(300)]
    public string? Description { get; set; }

    public List<Product> Products { get; set; } = new();
}
