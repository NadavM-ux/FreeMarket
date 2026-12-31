using System.ComponentModel.DataAnnotations;

namespace AiShop.Models;

public class User
{
    public int Id { get; set; }

    [Required, StringLength(80)]
    public string FullName { get; set; } = "";

    [Required, EmailAddress, StringLength(120)]
    public string Email { get; set; } = "";

    [StringLength(20)]
    public string? Phone { get; set; }

    [StringLength(200)]
    public string? Address { get; set; }

    /// <summary>Hashed with PasswordHasher (PBKDF2). The plain password is never stored.</summary>
    [Required]
    public string PasswordHash { get; set; } = "";

    public int RoleId { get; set; }
    public Role? Role { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public Cart? Cart { get; set; }
    public List<Order> Orders { get; set; } = new();
}
