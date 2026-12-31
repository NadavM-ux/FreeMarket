using AiShop.Models;
using Microsoft.EntityFrameworkCore;

namespace AiShop.Data;

public class ShopDbContext : DbContext
{
    public ShopDbContext(DbContextOptions<ShopDbContext> options) : base(options) { }

    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Review> Reviews => Set<Review>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Role>(e =>
        {
            e.Property(r => r.Name).HasMaxLength(20).IsRequired();
            e.HasIndex(r => r.Name).IsUnique();
        });

        b.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
            e.HasOne(u => u.Role).WithMany(r => r.Users).HasForeignKey(u => u.RoleId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Category>(e =>
        {
            e.HasIndex(c => c.Name).IsUnique();
        });

        b.Entity<Product>(e =>
        {
            e.Property(p => p.Name).HasMaxLength(100).IsRequired();
            e.Property(p => p.Description).HasMaxLength(2000).IsRequired();
            e.Property(p => p.ImageUrl).HasMaxLength(300);
            e.Property(p => p.Specifications).HasMaxLength(4000);
            e.Property(p => p.Price).HasColumnType("decimal(10,2)");
            e.HasOne(p => p.Category).WithMany(c => c.Products).HasForeignKey(p => p.CategoryId)
             .OnDelete(DeleteBehavior.Restrict);
            e.Ignore(p => p.IsVisible);
            // Two active products can never share a name (removed products keep theirs, so the index is filtered).
            e.HasIndex(p => p.Name).IsUnique().HasFilter("[IsDeleted] = 0");

            // Business rules enforced by the database itself (last line of defence):
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Product_Stock_NonNegative", "[StockQuantity] >= 0");
                t.HasCheckConstraint("CK_Product_Price_Positive", "[Price] > 0");
                t.HasCheckConstraint("CK_Product_Discount_Range",
                    "[DiscountPercent] IS NULL OR ([DiscountPercent] BETWEEN 1 AND 90)");
            });
        });

        b.Entity<Cart>(e =>
        {
            e.HasIndex(c => c.UserId).IsUnique();
            e.HasOne(c => c.User).WithOne(u => u.Cart).HasForeignKey<Cart>(c => c.UserId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<CartItem>(e =>
        {
            e.HasIndex(i => new { i.CartId, i.ProductId }).IsUnique();
            e.HasOne(i => i.Product).WithMany().HasForeignKey(i => i.ProductId)
             .OnDelete(DeleteBehavior.Cascade);
            e.ToTable(t => t.HasCheckConstraint("CK_CartItem_Quantity", "[Quantity] > 0"));
        });

        b.Entity<Order>(e =>
        {
            // Idempotency: one order per checkout id.
            e.HasIndex(o => o.CheckoutId).IsUnique();
            e.Property(o => o.Total).HasColumnType("decimal(10,2)");
            e.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(o => o.PaymentStatus).HasMaxLength(20);
            e.Property(o => o.PaymentMethod).HasMaxLength(20).IsRequired().HasDefaultValue("Card");
            e.Property(o => o.PaymentReference).HasMaxLength(64);
            e.Property(o => o.ShippingName).HasMaxLength(80);
            e.Property(o => o.ShippingAddress).HasMaxLength(200);
            e.HasOne(o => o.User).WithMany(u => u.Orders).HasForeignKey(o => o.UserId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<OrderItem>(e =>
        {
            e.Property(i => i.ProductName).HasMaxLength(100);
            e.Property(i => i.UnitPrice).HasColumnType("decimal(10,2)");
            e.Property(i => i.OriginalUnitPrice).HasColumnType("decimal(10,2)");
            // Restrict: a product that appears in orders can never be physically deleted.
            e.HasOne(i => i.Product).WithMany(p => p.OrderItems).HasForeignKey(i => i.ProductId)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(i => i.Order).WithMany(o => o.Items).HasForeignKey(i => i.OrderId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Review>(e =>
        {
            e.Property(r => r.Comment).HasMaxLength(Review.MaxComment).IsRequired();
            // One review per customer and product, also when the form is sent twice at the same moment.
            e.HasIndex(r => new { r.ProductId, r.UserId }).IsUnique();
            e.HasOne(r => r.Product).WithMany().HasForeignKey(r => r.ProductId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(r => r.User).WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
            e.ToTable(t => t.HasCheckConstraint("CK_Review_Rating", "[Rating] BETWEEN 1 AND 5"));
        });
    }
}
