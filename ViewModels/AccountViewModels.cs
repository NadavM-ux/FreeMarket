using System.ComponentModel.DataAnnotations;

namespace AiShop.ViewModels;

public class LoginViewModel
{
    [Required(ErrorMessage = "Please enter your email")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Please enter your password")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Display(Name = "Remember me")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    [Required(ErrorMessage = "Full name is required")]
    [StringLength(80, MinimumLength = 2, ErrorMessage = "Full name must be 2-80 characters")]
    [RegularExpression(@"^[A-Za-zÀ-ɏ֐-׿ '\-\.]+$", ErrorMessage = "Full name may contain letters, spaces, apostrophes and hyphens only")]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Email is required")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address")]
    [StringLength(120)]
    public string Email { get; set; } = "";

    [Phone(ErrorMessage = "Please enter a valid phone number")]
    [StringLength(20)]
    public string? Phone { get; set; }

    [StringLength(200)]
    [Display(Name = "Shipping address")]
    public string? Address { get; set; }

    [Required(ErrorMessage = "Password is required")]
    [StringLength(64, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters")]
    [RegularExpression(@"^(?=.*[A-Za-z])(?=.*\d).+$", ErrorMessage = "Password must contain at least one letter and one digit")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Please confirm your password")]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match")]
    [DataType(DataType.Password)]
    [Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = "";
}
