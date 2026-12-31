using System.Text.Json;
using AiShop.Data;
using AiShop.Services;
using AiShop.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiShop.Controllers;

/// <summary>
/// AI shopping assistant endpoint.
/// Flow: browser --(POST JSON)--> ChatController --> CatalogService (DB products)
///       --> AiAssistantService --(HTTPS)--> external AI API
///       --> server validates returned product ids against the DB --> JSON back to the browser.
/// </summary>
public class ChatController : Controller
{
    private const string HistoryKey = "ChatHistory";
    private const int MaxMessageLength = 500;
    private const int MaxHistoryTurns = 8;

    private readonly ShopDbContext _db;
    private readonly CatalogService _catalog;
    private readonly AiAssistantService _ai;
    private readonly ProductImages _images;
    private readonly RecommendationService _recommendations;
    private readonly ILogger<ChatController> _log;

    public ChatController(ShopDbContext db, CatalogService catalog, AiAssistantService ai, ProductImages images,
        RecommendationService recommendations, ILogger<ChatController> log)
    {
        _recommendations = recommendations;
        _images = images;
        _db = db;
        _catalog = catalog;
        _ai = ai;
        _log = log;
    }

    // POST /Chat/Ask   Content-Type: application/json   {"message":"..."}
    [HttpPost, ValidateAntiForgeryToken]
    [Produces("application/json")]
    public async Task<IActionResult> Ask([FromBody] ChatRequest request, CancellationToken ct)
    {
        var message = request?.Message?.Trim() ?? "";
        if (message.Length == 0)
            return BadRequest(new { error = "Please type a question." });                         // 400
        if (message.Length > MaxMessageLength)
            return BadRequest(new { error = $"Your question is too long (max {MaxMessageLength} characters)." });

        var history = ReadHistory();

        // 1. Server retrieves the relevant products from the database.
        var products = await _catalog.GetRelevantForAiAsync(message);
        //    For personal advice (bonus): the names of the products this customer bought. No name, address or price is sent.
        var purchases = User.GetUserId() is int userId && !User.IsAdmin() ? await _recommendations.PurchasesAsync(userId) : new();

        // 2. Server calls the external AI API with the question + product information.
        AiAnswer answer;
        try
        {
            answer = await _ai.AskAsync(message, products, history, purchases, ct);
        }
        catch (AiUnavailableException ex)
        {
            _log.LogWarning("AI unavailable: {Message}", ex.Message);
            // The shop keeps working - only the chat shows an error.
            return StatusCode(ex.StatusCode, new { error = ex.Message });                        // 502 / 503 / 504
        }

        // 3. Server verifies every product id the AI returned against the database.
        //    The AI's "mode" is only a hint: it can never switch these checks off.
        var mode = (answer.Mode ?? "none").ToLowerInvariant();
        if (mode is not ("recommend" or "compare" or "info")) mode = "none";
        var isLookup = mode is "compare" or "info";       // the customer asked about specific products
        var budget = CatalogService.ParseBudget(message);
        var requestedIds = answer.ProductIds.Distinct().ToList();
        var now = DateTime.Now;

        var dbProducts = await _catalog.Visible()          // hidden / removed products can never come back
            .Include(p => p.Category)
            .Where(p => requestedIds.Contains(p.Id))
            .AsNoTracking().ToListAsync(ct);

        var valid = requestedIds
            .Select(id => dbProducts.FirstOrDefault(p => p.Id == id))
            .Where(p => p != null)
            .Select(p => p!)
            // Out-of-stock products are ignored. The only exception: the customer named that exact product
            // in a comparison / information question - then it is shown, clearly marked "Out of stock".
            .Where(p => p.StockQuantity > 0 || (isLookup && CatalogService.MentionsProduct(message, p.Name)))
            // A stated budget is always enforced for products the customer did not name.
            .Where(p => budget == null || Pricing.EffectivePrice(p, now) <= budget
                        || (isLookup && CatalogService.MentionsProduct(message, p.Name)))
            .Take(3)
            .ToList();

        // The texts our own server writes into a reply follow the language of the answer (Hebrew or English).
        bool hebrew = AiAssistantService.AnswerLanguage(message) == "Hebrew";
        var reply = answer.Answer.Trim();
        bool nothingFound = valid.Count == 0 && (requestedIds.Count > 0 || mode == "recommend");
        if (nothingFound)
            reply = hebrew
                ? "מצטערים, לא מצאנו בחנות מוצרים שמתאימים לבקשה. נסו לשנות את התקציב או את הדרישות."
                : "Sorry, I could not find suitable products in our shop for that request. Try changing the budget or the requirements.";
        else if (valid.Count < requestedIds.Count)
            reply += "\n\n" + (hebrew
                ? "(חלק מההצעות הוסרו כי הן אינן זמינות, חורגות מהתקציב או מעבר למגבלה של שלושה מוצרים. המוצרים שמוצגים למטה אומתו מול הקטלוג שלנו.)"
                : "(Some suggestions were removed because they are unavailable, over your budget, or beyond the limit of three. " +
                  "The products shown below are verified against our catalog.)");

        // 4. Fact-check of the AI's own sentence: every amount of money in it must be a real catalog price.
        var unverified = CatalogService.UnverifiedPrices(answer.Answer, products, message, requestedIds);
        if (unverified.Count > 0)
        {
            _log.LogWarning("AI reply contains {Count} amount(s) that match no catalog price: {Amounts}",
                unverified.Count, string.Join(", ", unverified));
            if (!nothingFound)
                reply += "\n\n" + (hebrew
                    ? "(הערה: מחיר שהוזכר למעלה לא אומת מול הקטלוג שלנו. יש להסתמך על המחירים שמופיעים בכרטיסי המוצרים ובדפי המוצרים.)"
                    : "(Note: a price mentioned above could not be confirmed against our catalog. " +
                      "Please rely on the prices shown on the product cards and product pages.)");
        }

        var response = new ChatResponse
        {
            Reply = reply,
            Mode = mode,
            IgnoredIds = requestedIds.Count - valid.Count,
            CanAddToCart = !User.IsAdmin(),
            Products = valid.Select(p => new ChatProductDto
            {
                Id = p.Id,
                Name = p.Name,
                Category = p.Category!.Name,
                ImageUrl = p.ImageUrl,
                PhotoUrl = _images.Photo(p.ImageUrl),
                CutoutUrl = _images.Cutout(p.ImageUrl),
                Price = p.Price,
                EffectivePrice = Pricing.EffectivePrice(p, now),
                DiscountPercent = Pricing.IsDiscountActive(p, now) ? p.DiscountPercent : null,
                Stock = p.StockQuantity,
                Specs = CatalogService.ParseSpecs(p.Specifications).Take(4)
                    .Select(s => string.IsNullOrEmpty(s.Key) ? s.Value : $"{s.Key}: {s.Value}").ToList(),
                Url = Url.Action("Details", "Products", new { id = p.Id }) ?? ""
            }).ToList()
        };

        // Conversation history (bonus) is kept in the session.
        history.Add(new ChatTurn("user", message));
        history.Add(new ChatTurn("assistant", reply));
        WriteHistory(history);

        return Ok(response);                                                                     // 200
    }

    // GET /Chat/History -> previous messages of this session
    [HttpGet]
    public IActionResult History() => Json(ReadHistory());

    // POST /Chat/Clear
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Clear()
    {
        HttpContext.Session.Remove(HistoryKey);
        return NoContent();                                                                      // 204
    }

    private List<ChatTurn> ReadHistory()
    {
        var json = HttpContext.Session.GetString(HistoryKey);
        if (string.IsNullOrEmpty(json)) return new();
        try { return JsonSerializer.Deserialize<List<ChatTurn>>(json) ?? new(); }
        catch (JsonException) { return new(); }
    }

    private void WriteHistory(List<ChatTurn> history)
    {
        var trimmed = history.Skip(Math.Max(0, history.Count - MaxHistoryTurns * 2)).ToList();
        HttpContext.Session.SetString(HistoryKey, JsonSerializer.Serialize(trimmed));
    }
}
