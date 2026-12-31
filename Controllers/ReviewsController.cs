using AiShop.Models;
using AiShop.Services;
using AiShop.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiShop.Controllers;

/// <summary>Writing and deleting reviews. They are shown on the product page (ProductsController.Details).</summary>
public class ReviewsController : Controller
{
    private readonly ReviewService _reviews;
    private readonly CatalogService _catalog;

    public ReviewsController(ReviewService reviews, CatalogService catalog)
    {
        _reviews = reviews;
        _catalog = catalog;
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Role.Customer)]
    public async Task<IActionResult> Save(ReviewInput input)
    {
        if (!await _catalog.Visible().AnyAsync(p => p.Id == input.ProductId)) return NotFound();     // hidden or removed

        var error = ModelState.IsValid
            ? await _reviews.SaveAsync(User.GetUserId()!.Value, input.ProductId, input.Rating!.Value, input.Comment?.Trim() ?? "")
            : string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).Distinct());
        if (error == null) TempData["ReviewSaved"] = "Thank you. Your review is on the page.";
        else
        {
            TempData["ReviewError"] = error;
            // Keep what was typed, so it does not have to be written again
            TempData["ReviewDraft"] = input.Comment is { Length: > Review.MaxComment } c ? c[..Review.MaxComment] : input.Comment;
            TempData["ReviewRating"] = input.Rating;
        }
        return BackToReviews(input.ProductId);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Role.Customer + "," + Role.Admin)]
    public async Task<IActionResult> Delete(int id, int productId)
    {
        if (await _reviews.DeleteAsync(id, User.GetUserId(), User.IsAdmin())) TempData["ReviewSaved"] = "The review was deleted.";
        else TempData["ReviewError"] = "This review does not exist, or it is not yours.";
        return BackToReviews(productId);
    }

    private IActionResult BackToReviews(int productId) => RedirectToAction("Details", "Products", new { id = productId }, "reviews");
}
