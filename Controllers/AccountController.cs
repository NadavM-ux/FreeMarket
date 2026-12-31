using System.Security.Claims;
using AiShop.Data;
using AiShop.Models;
using AiShop.Services;
using AiShop.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiShop.Controllers;

public class AccountController : Controller
{
    private readonly ShopDbContext _db;
    private readonly CartService _cart;
    private readonly ShopEmails _emails;
    private readonly PasswordHasher<User> _hasher = new();

    public AccountController(ShopDbContext db, CartService cart, ShopEmails emails)
    {
        _emails = emails;
        _db = db;
        _cart = cart;
    }

    // GET /Account/Login
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    // POST /Account/Login
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var email = model.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Email == email);
        if (user == null ||
            _hasher.VerifyHashedPassword(user, user.PasswordHash, model.Password) == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError("", "Incorrect email or password.");
            return View(model);
        }

        await SignInAsync(user, model.RememberMe);
        if (user.Role!.Name == Role.Customer)
            await _cart.MergeGuestCartAsync(user.Id);   // keep what the guest added before logging in
        else
            HttpContext.Session.Remove(CartService.SessionKey);   // admins do not shop

        TempData["Success"] = $"You are logged in as {user.FullName}.";
        if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            return Redirect(model.ReturnUrl);
        return user.Role!.Name == Role.Admin
            ? RedirectToAction("Index", "Admin")
            : RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        return View(new RegisterViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        var email = (model.Email ?? "").Trim().ToLowerInvariant();
        if (email.Length > 0 && await _db.Users.AnyAsync(u => u.Email == email))
            ModelState.AddModelError(nameof(model.Email), "An account with this email already exists.");

        if (!ModelState.IsValid) return View(model);

        var customerRole = await _db.Roles.FirstAsync(r => r.Name == Role.Customer);
        var user = new User
        {
            FullName = model.FullName.Trim(),
            Email = email,
            Phone = model.Phone?.Trim(),
            Address = model.Address?.Trim(),
            RoleId = customerRole.Id,
            Role = customerRole
        };
        user.PasswordHash = _hasher.HashPassword(user, model.Password);
        _db.Users.Add(user);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)   // unique e-mail index: the same form was sent twice at the same moment
        {
            ModelState.AddModelError(nameof(model.Email), "An account with this email already exists. Try logging in.");
            return View(model);
        }

        await SignInAsync(user, false);
        await _cart.MergeGuestCartAsync(user.Id);
        _emails.Welcome(user);
        TempData["Success"] = "Your account was created and you are logged in.";
        return RedirectToAction("Index", "Home");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        HttpContext.Session.Clear();
        TempData["Success"] = "You have been logged out.";
        return RedirectToAction("Index", "Home");
    }

    // Shown when a logged-in user tries to open a page of another role (e.g. a customer opening /Admin).
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    [Authorize]
    public async Task<IActionResult> Profile()
    {
        var id = User.GetUserId();
        var user = await _db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == id);
        if (user == null) return NotFound();
        return View(user);
    }

    private async Task SignInAsync(User user, bool persistent)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role!.Name)
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = persistent });
    }
}
