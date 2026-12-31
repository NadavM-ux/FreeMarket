using System.Net;
using System.Text;
using AiShop.Data;
using AiShop.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AiShop.Services;

/// <summary>
/// The emails of the shop: welcome, order confirmed, order status, order cancelled. All values come from the database.
/// Nothing here may break a purchase that is already done, so every problem is logged and swallowed.
/// </summary>
public class ShopEmails
{
    private readonly ShopDbContext _db;
    private readonly EmailSender _sender;
    private readonly string _site;
    private readonly ILogger<ShopEmails> _log;

    public ShopEmails(ShopDbContext db, EmailSender sender, IOptionsMonitor<SmtpOptions> options, ILogger<ShopEmails> log)
    {
        _db = db;
        _sender = sender;
        _site = options.CurrentValue.SiteUrl.TrimEnd('/');
        _log = log;
    }

    public void Welcome(User user) => _sender.Queue(Letter(user.Email, "Welcome to FreeMarket", $"Welcome, {FirstName(user.FullName)}",
        "Your account is ready. Your cart is saved in it, and you can follow every order from your account.", null, "Go to the shop", "/"));

    public Task OrderPlacedAsync(int orderId) => ForOrderAsync(orderId, o => Letter(o.User!.Email,
        $"Order #{o.Id} is confirmed", $"Thank you, {FirstName(o.User.FullName)}",
        $"Order #{o.Id} is confirmed and paid by {(o.PaymentMethod == PaymentRequest.PayPal ? "PayPal" : "card")}. We will write again when it is on its way.",
        o, "View order", $"/Orders/Details/{o.Id}"));

    public Task StatusChangedAsync(int orderId) => ForOrderAsync(orderId, o =>
    {
        var (title, text) = o.Status switch
        {
            OrderStatus.Processing => ("is being prepared", "We are packing your items now."),
            OrderStatus.Shipped => ("is on its way", $"Your items were sent to {o.ShippingAddress}."),
            OrderStatus.Delivered => ("was delivered", "We hope you enjoy it."),
            _ => ("was updated", $"The status is now {o.Status}.")
        };
        return Letter(o.User!.Email, $"Order #{o.Id} {title}", $"Order #{o.Id} {title}", text, o, "View order", $"/Orders/Details/{o.Id}");
    });

    public Task OrderCancelledAsync(int orderId) => ForOrderAsync(orderId, o => Letter(o.User!.Email,
        $"Order #{o.Id} was cancelled", $"Order #{o.Id} was cancelled",
        $"You asked us to cancel this order. Your payment of {o.Total:C} was refunded.", o, "View order", $"/Orders/Details/{o.Id}"));

    public EmailMessage Test(string to) => Letter(to, "Test email from FreeMarket", "Email works",
        "The shop reached your mail server and sent this message over SMTP.", null, "Go to the shop", "/");

    private async Task ForOrderAsync(int orderId, Func<Order, EmailMessage> write)
    {
        try
        {
            var order = await _db.Orders.AsNoTracking().Include(o => o.User).Include(o => o.Items).FirstAsync(o => o.Id == orderId);
            _sender.Queue(write(order));
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "The email about order {OrderId} could not be written.", orderId);
        }
    }

    private static string FirstName(string fullName) => fullName.Trim().Split(' ')[0];

    /// <summary>One layout for every email, as HTML and as plain text. Mail programs need tables and inline styles.</summary>
    private EmailMessage Letter(string to, string subject, string title, string text, Order? order, string button, string path)
    {
        static string H(string s) => WebUtility.HtmlEncode(s);
        var html = new StringBuilder();
        var plain = new StringBuilder().AppendLine(title).AppendLine().AppendLine(text).AppendLine();
        html.Append($"""
            <!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width"></head><body style="margin:0;padding:32px 16px;background:#f7f6f2;font-family:Arial,Helvetica,sans-serif;color:#16160f">
            <table role="presentation" align="center" width="100%" style="max-width:560px;margin:0 auto;border-collapse:collapse">
            <tr><td style="padding:0 0 16px;font-size:18px;font-weight:bold">FreeMarket</td></tr>
            <tr><td style="background:#ffffff;border:1px solid #e4e2da;border-radius:16px;padding:32px">
            <h1 style="margin:0 0 12px;font-size:26px;line-height:1.2">{H(title)}</h1>
            <p style="margin:0 0 24px;font-size:16px;line-height:1.5">{H(text)}</p>
            """);
        if (order != null)
        {
            const string cell = "padding:12px 0;border-top:1px solid #e4e2da;font-size:15px;line-height:1.4";
            html.Append("<table role=\"presentation\" width=\"100%\" style=\"border-collapse:collapse;margin:0 0 24px\">");
            foreach (var i in order.Items)
            {
                var sum = (i.UnitPrice * i.Quantity).ToString("C");
                html.Append($"<tr><td style=\"{cell}\">{H(i.ProductName)}<br><span style=\"color:#6b6a62\">{i.Quantity} &times; {H(i.UnitPrice.ToString("C"))}</span></td><td align=\"right\" valign=\"top\" style=\"{cell}\">{H(sum)}</td></tr>");
                plain.AppendLine($"{i.Quantity} x {i.ProductName}: {sum}");
            }
            html.Append($"<tr><td style=\"{cell};font-weight:bold\">Total</td><td align=\"right\" style=\"{cell};font-weight:bold\">{H(order.Total.ToString("C"))}</td></tr></table>");
            html.Append($"<p style=\"margin:0 0 24px;font-size:14px;line-height:1.5;color:#6b6a62\">Deliver to: {H(order.ShippingName)}, {H(order.ShippingAddress)}</p>");
            plain.AppendLine($"Total: {order.Total:C}").AppendLine($"Deliver to: {order.ShippingName}, {order.ShippingAddress}").AppendLine();
        }
        html.Append($"""
            <a href="{H(_site + path)}" style="display:inline-block;background:#16160f;color:#ffffff;text-decoration:none;border-radius:24px;padding:13px 24px;font-size:15px">{H(button)}</a>
            </td></tr>
            <tr><td style="padding:16px 0 0;font-size:12px;line-height:1.5;color:#6b6a62">A student project. Payments use test money only.</td></tr>
            </table></body></html>
            """);
        plain.AppendLine($"{button}: {_site}{path}").AppendLine().AppendLine("FreeMarket. A student project. Payments use test money only.");
        return new EmailMessage(to, subject, html.ToString(), plain.ToString());
    }
}
