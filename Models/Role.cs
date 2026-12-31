namespace AiShop.Models;

/// <summary>A user role: "Admin" or "Customer".</summary>
public class Role
{
    public const string Admin = "Admin";
    public const string Customer = "Customer";

    public int Id { get; set; }
    public string Name { get; set; } = "";

    public List<User> Users { get; set; } = new();
}
