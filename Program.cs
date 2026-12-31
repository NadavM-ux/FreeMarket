using System.Globalization;
using AiShop.Data;
using AiShop.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

// The shop works in Israeli shekels: English number/date formats with the ₪ currency sign (₪1,290.00),
// whatever the PC's regional settings are.
var shopCulture = new CultureInfo("en-US");
shopCulture.NumberFormat.CurrencySymbol = "₪";
CultureInfo.DefaultThreadCurrentCulture = shopCulture;
CultureInfo.DefaultThreadCurrentUICulture = shopCulture;

var builder = WebApplication.CreateBuilder(args);

// ---------- MVC ----------
builder.Services.AddControllersWithViews(options =>
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);

// ---------- Database (SQL Server + Entity Framework Core) ----------
// The connection string is read ONCE at startup. The database is created and seeded at startup too,
// so editing appsettings.json while the site is running must not point live requests at another database.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is missing in appsettings.json.");
builder.Services.AddDbContext<ShopDbContext>(options => options.UseSqlServer(connectionString));

// ---------- Authentication (cookie) + roles ----------
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.Name = "FreeMarket.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.SlidingExpiration = true;
        options.Events.OnValidatePrincipal = async context =>
        {
            // Example: the database was recreated, or an account was removed, while the browser kept its cookie.
            var db = context.HttpContext.RequestServices.GetRequiredService<ShopDbContext>();
            var role = context.Principal!.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            if (context.Principal.GetUserId() is not int id || !await db.Users.AnyAsync(u => u.Id == id && u.Role!.Name == role))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });
builder.Services.AddAuthorization();

// ---------- Session (guest cart, AI chat history, a checkout that waits for PayPal) ----------
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.Name = "FreeMarket.Session";
    options.IdleTimeout = TimeSpan.FromHours(2);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
});
builder.Services.AddHttpContextAccessor();

// ---------- Application services ----------
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<ReviewService>();
builder.Services.AddScoped<RecommendationService>();
builder.Services.AddSingleton<ProductImages>();
builder.Services.AddScoped<CartService>();
builder.Services.AddScoped<CheckoutService>();

// ---------- Payments: the card sandbox + PayPal (sandbox API, or the built-in demo wallet when there are no keys) ----------
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<PaymentSimulator>();
builder.Services.Configure<PayPalOptions>(builder.Configuration.GetSection("PayPal"));
var payPal = builder.Configuration.GetSection("PayPal").Get<PayPalOptions>() ?? new PayPalOptions();
payPal.EnsureSandbox();   // never the live PayPal
if (payPal.IsConfigured)
{
    builder.Services.AddHttpClient<IPayPalGateway, PayPalSandboxGateway>(client =>
    {
        client.BaseAddress = new Uri(payPal.BaseUrl.EndsWith('/') ? payPal.BaseUrl : payPal.BaseUrl + "/");
        client.Timeout = TimeSpan.FromSeconds(payPal.TimeoutSeconds);
    });
}
else
{
    builder.Services.AddSingleton<PayPalDemoGateway>();
    builder.Services.AddSingleton<IPayPalGateway>(sp => sp.GetRequiredService<PayPalDemoGateway>());
}

// ---------- Email over SMTP (sent in the background) ----------
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddSingleton<EmailSender>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<EmailSender>());
builder.Services.AddScoped<ShopEmails>();

// ---------- AI assistant (external API, called from the server only) ----------
builder.Services.Configure<AiOptions>(builder.Configuration.GetSection("Ai"));
builder.Services.AddSingleton<AiFailureSwitch>();
builder.Services.AddHttpClient<AiAssistantService>((sp, client) =>
{
    var ai = sp.GetRequiredService<IOptionsMonitor<AiOptions>>().CurrentValue;
    client.BaseAddress = new Uri(ai.BaseUrl.EndsWith('/') ? ai.BaseUrl : ai.BaseUrl + "/");
    client.Timeout = TimeSpan.FromSeconds(ai.TotalTimeoutSeconds + 5);   // safety net; each try has its own shorter limit
});

builder.Services.AddHsts(o => o.MaxAge = TimeSpan.FromDays(30));

var app = builder.Build();

// ---------- Create + seed the database ----------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ShopDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    await DbSeeder.SeedAsync(db, app.Environment, logger);
}

// ---------- HTTP pipeline ----------
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/Home/Status/{0}");   // friendly 404 / 403 / 400 pages

app.Use((context, next) =>
{
    // Same culture for every request (prices, dates, model binding of decimals).
    CultureInfo.CurrentCulture = shopCulture;
    CultureInfo.CurrentUICulture = shopCulture;
    return next();
});
app.UseHttpsRedirection();   // all traffic (including payment) goes over HTTPS
app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
