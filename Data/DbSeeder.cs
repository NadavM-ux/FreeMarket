using System.Text.Json;
using AiShop.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AiShop.Data;

/// <summary>Creates the database (if missing) and fills it with realistic demo data on first run.</summary>
public static class DbSeeder
{
    private record SeedCategory(string name, string description);
    private record SeedProduct(string slug, string name, string category, decimal price, int stock,
        string description, string specs, bool hidden = false, string? image = null, int? discount = null);
    private record SeedFile(List<SeedCategory> categories, List<SeedProduct> products);

    public static async Task SeedAsync(ShopDbContext db, IWebHostEnvironment env, ILogger logger)
    {
        try
        {
            await db.Database.EnsureCreatedAsync();
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
        {
            logger.LogCritical("Cannot connect to SQL Server ({Message}). Check that the SQL Server (SQLEXPRESS) service is running " +
                               "and that ConnectionStrings:DefaultConnection in appsettings.json is correct.", ex.Message);
            throw;
        }

        // EnsureCreated never changes a database that already exists. A database made before the unique
        // product-name index was added gets that index here (the statement does nothing when it is already there).
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Products_Name' AND object_id = OBJECT_ID('Products')) " +
                "CREATE UNIQUE INDEX IX_Products_Name ON Products(Name) WHERE IsDeleted = 0");
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
        {
            logger.LogWarning("Could not add the unique product-name index ({Message}). " +
                              "Two active products probably share a name: rename one of them and restart.", ex.Message);
        }
        // The same for the two payment columns: a database made before PayPal was added gets them here, its orders are kept.
        await db.Database.ExecuteSqlRawAsync(
            "IF COL_LENGTH('Orders', 'PaymentMethod') IS NULL " +
            "ALTER TABLE Orders ADD PaymentMethod nvarchar(20) NOT NULL DEFAULT 'Card', PaymentReference nvarchar(64) NULL");
        // And for the Reviews table (the same definition as in ShopDbContext).
        bool newReviews = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sys.tables WHERE name = 'Reviews'").SingleAsync() == 0;
        if (newReviews) await db.Database.ExecuteSqlRawAsync(
            "CREATE TABLE Reviews (Id int IDENTITY NOT NULL CONSTRAINT PK_Reviews PRIMARY KEY, " +
            "ProductId int NOT NULL CONSTRAINT FK_Reviews_Products_ProductId REFERENCES Products(Id) ON DELETE CASCADE, " +
            "UserId int NOT NULL CONSTRAINT FK_Reviews_Users_UserId REFERENCES Users(Id) ON DELETE CASCADE, " +
            "Rating int NOT NULL CONSTRAINT CK_Review_Rating CHECK (Rating BETWEEN 1 AND 5), " +
            "Comment nvarchar(1000) NOT NULL, CreatedAt datetime2 NOT NULL); " +
            "CREATE UNIQUE INDEX IX_Reviews_ProductId_UserId ON Reviews(ProductId, UserId); " +
            "CREATE INDEX IX_Reviews_UserId ON Reviews(UserId);");

        var seed = JsonSerializer.Deserialize<SeedFile>(
            await File.ReadAllTextAsync(Path.Combine(env.ContentRootPath, "Data", "seed-products.json")))!;
        if (await db.Roles.AnyAsync())      // already seeded: only bring the catalog up to date
        {
            await UpdateCatalogAsync(db, seed, logger);
            if (newReviews) await AddDemoReviewsAsync(db);
            return;
        }

        logger.LogInformation("Seeding demo data...");

        // ----- roles & users -----
        var adminRole = new Role { Name = Role.Admin };
        var customerRole = new Role { Name = Role.Customer };
        db.Roles.AddRange(adminRole, customerRole);

        var hasher = new PasswordHasher<User>();
        User MakeUser(string name, string email, string password, Role role, string? phone, string? address)
        {
            var u = new User { FullName = name, Email = email, Role = role, Phone = phone, Address = address };
            u.PasswordHash = hasher.HashPassword(u, password);
            return u;
        }

        var admin = MakeUser("Shira Admon", "admin@freemarket.com", "Admin@123", adminRole, "03-555-0100", "FreeMarket HQ, 12 Rothschild Blvd, Tel Aviv");
        var noa = MakeUser("Noa Levi", "noa.levi@example.com", "Customer@123", customerRole, "052-381-4471", "7 Herzl St, Haifa");
        var daniel = MakeUser("Daniel Cohen", "daniel.cohen@example.com", "Customer@123", customerRole, "054-902-1188", "21 Jabotinsky St, Ramat Gan");
        var maya = MakeUser("Maya Friedman", "maya.friedman@example.com", "Customer@123", customerRole, "050-774-3302", "3 Ben Yehuda St, Jerusalem");
        var omer = MakeUser("Omer Shapiro", "omer.shapiro@example.com", "Customer@123", customerRole, "053-610-9925", "45 Weizmann St, Rehovot");
        db.Users.AddRange(admin, noa, daniel, maya, omer);

        // ----- categories & products (from Data/seed-products.json) -----
        var categories = seed.categories.ToDictionary(c => c.name, c => new Category { Name = c.name, Description = c.description });
        db.Categories.AddRange(categories.Values);

        var products = seed.products.Select(p => MakeProduct(p, categories[p.category])).ToList();
        db.Products.AddRange(products);

        await db.SaveChangesAsync();

        var now = DateTime.Now;

        // ----- past orders (so popularity sorting and admin history have data) -----
        Order MakeOrder(User u, int daysAgo, OrderStatus status, params (string name, int qty)[] lines)
        {
            var o = new Order
            {
                CheckoutId = Guid.NewGuid(), User = u, CreatedAt = now.AddDays(-daysAgo), Status = status,
                PaymentStatus = "Paid", ShippingName = u.FullName, ShippingAddress = u.Address ?? ""
            };
            foreach (var (name, qty) in lines)
            {
                var p = products.First(x => x.Name == name);
                o.Items.Add(new OrderItem { Product = p, ProductName = p.Name, OriginalUnitPrice = p.Price, UnitPrice = p.Price, Quantity = qty });
            }
            o.Total = o.Items.Sum(i => i.UnitPrice * i.Quantity);
            return o;
        }

        db.Orders.AddRange(
            MakeOrder(noa, 40, OrderStatus.Delivered, ("Apple AirPods Pro 2 (USB-C)", 1), ("Apple MagSafe Charger (1 m)", 2)),
            MakeOrder(noa, 12, OrderStatus.Shipped, ("Apple MacBook Air 13\" M3", 1)),
            MakeOrder(daniel, 30, OrderStatus.Delivered, ("Samsung Galaxy S24 Ultra 512 GB", 1), ("Samsung Galaxy Buds3 Pro", 1)),
            MakeOrder(daniel, 3, OrderStatus.Processing, ("Logitech MX Master 3S", 2), ("Keychron K2 Wireless Mechanical Keyboard", 1)),
            MakeOrder(maya, 20, OrderStatus.Delivered, ("Apple AirPods Pro 2 (USB-C)", 2), ("Fitbit Charge 6", 1)),
            MakeOrder(maya, 1, OrderStatus.Pending, ("Apple iPad (10th gen) 64 GB", 1)),
            MakeOrder(omer, 15, OrderStatus.Delivered, ("Sony WH-1000XM5", 1), ("Anker 737 Power Bank 24,000 mAh", 1)),
            MakeOrder(omer, 5, OrderStatus.Shipped, ("Apple AirPods Pro 2 (USB-C)", 1), ("Lenovo IdeaPad Slim 5 14", 1))
        );
        await db.SaveChangesAsync();
        await AddDemoReviewsAsync(db);
        logger.LogInformation("Seeding finished: {Count} products.", products.Count);
    }

    /// <summary>Demo reviews by the demo customers, only for products they really have in a paid demo order.</summary>
    private static async Task AddDemoReviewsAsync(ShopDbContext db)
    {
        var demo = new (string Email, string Product, int Rating, int DaysAgo, string Comment)[]
        {
            ("noa.levi@example.com", "Apple AirPods Pro 2 (USB-C)", 5, 33, "The noise cancelling makes the train to Haifa quiet. They fall out sometimes when I run."),
            ("noa.levi@example.com", "Apple MacBook Air 13\" M3", 4, 6, "Light, silent, and the battery lasts a full day of lectures. Two USB-C ports are not a lot."),
            ("maya.friedman@example.com", "Apple AirPods Pro 2 (USB-C)", 4, 14, "Bought two pairs. Good sound and the case charges over USB-C. The price is high."),
            ("omer.shapiro@example.com", "Apple AirPods Pro 2 (USB-C)", 5, 2, ""),
            ("omer.shapiro@example.com", "Sony WH-1000XM5", 4, 9, "Comfortable for long flights. The case takes a lot of room in a bag."),
            ("omer.shapiro@example.com", "Anker 737 Power Bank 24,000 mAh", 3, 9, "It charges my laptop, but it is heavy. Leave it at home if you only need it for a phone."),
            ("daniel.cohen@example.com", "Logitech MX Master 3S", 5, 1, "One for work and one for home. The scroll wheel is the reason to buy it.")
        };
        foreach (var d in demo)
        {
            var item = await db.OrderItems.Where(i => i.ProductName == d.Product && i.Order!.User!.Email == d.Email && i.Order.PaymentStatus == "Paid")
                .Select(i => new { i.ProductId, i.Order!.UserId }).FirstOrDefaultAsync();
            if (item != null) db.Reviews.Add(new Review
                { ProductId = item.ProductId, UserId = item.UserId, Rating = d.Rating, Comment = d.Comment, CreatedAt = DateTime.Now.AddDays(-d.DaysAgo) });
        }
        await db.SaveChangesAsync();
    }

    private static Product MakeProduct(SeedProduct p, Category category)
    {
        var now = DateTime.Now;
        return new Product
        {
            Name = p.name,
            Description = p.description,
            Specifications = p.specs,
            Category = category,
            Price = p.price,
            StockQuantity = p.stock,
            IsHidden = p.hidden,
            ImageUrl = p.image?.StartsWith('/') == true ? p.image : $"/images/products/{p.image ?? p.slug + ".svg"}",
            CreatedAt = now,
            // A discount starts yesterday and ends at 23:59 five days from now (under the 7-day maximum).
            DiscountPercent = p.discount,
            DiscountStart = p.discount == null ? null : now.Date.AddDays(-1),
            DiscountEnd = p.discount == null ? null : now.Date.AddDays(5).AddHours(23).AddMinutes(59)
        };
    }

    /// <summary>
    /// A database made with an older catalog gets the new products once, and some old demo products are hidden. They are not
    /// deleted: past orders need them, and an admin can show them again. Products that an admin added are left alone.
    /// </summary>
    private static async Task UpdateCatalogAsync(ShopDbContext db, SeedFile seed, ILogger logger)
    {
        var added = seed.products.Where(p => p.image?.StartsWith("/images/photos/") == true).ToList();     // the new products are the ones with a photo
        var names = added.Select(p => p.name).ToList();
        if (await db.Products.AnyAsync(p => names.Contains(p.Name))) return;      // done before

        var categories = await db.Categories.ToDictionaryAsync(c => c.Name);
        foreach (var c in seed.categories.Where(c => added.Any(p => p.category == c.name) && !categories.ContainsKey(c.name)))
            categories[c.name] = db.Categories.Add(new Category { Name = c.name, Description = c.description }).Entity;
        db.Products.AddRange(added.Select(p => MakeProduct(p, categories[p.category])));

        var older = seed.products.Except(added).ToDictionary(p => p.name, p => p.hidden);
        foreach (var p in await db.Products.Where(p => older.Keys.Contains(p.Name)).ToListAsync()) p.IsHidden = older[p.Name];
        await db.SaveChangesAsync();        // one transaction: all of it or nothing
        logger.LogInformation("Catalog updated: {Added} new products, some old ones are hidden.", added.Count);
    }
}
