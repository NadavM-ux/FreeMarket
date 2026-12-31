using AiShop.Models;

namespace AiShop.Services;

/// <summary>Single place for price rules, so cart, checkout, catalog and AI all agree.</summary>
public static class Pricing
{
    public const int MaxDiscountDays = 7;

    public static bool IsDiscountActive(Product p, DateTime now) =>
        p.DiscountPercent is > 0 &&
        p.DiscountStart.HasValue && p.DiscountEnd.HasValue &&
        p.DiscountStart.Value <= now && p.DiscountEnd.Value >= now;

    public static decimal EffectivePrice(Product p, DateTime now) =>
        IsDiscountActive(p, now)
            ? Math.Round(p.Price * (100 - p.DiscountPercent!.Value) / 100m, 2, MidpointRounding.AwayFromZero) // same as SQL ROUND()
            : p.Price;
}
