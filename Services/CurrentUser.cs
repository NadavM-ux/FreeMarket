using System.Security.Claims;
using AiShop.Models;

namespace AiShop.Services;

public static class CurrentUser
{
    public static int? GetUserId(this ClaimsPrincipal user)
    {
        var id = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(id, out var v) ? v : null;
    }

    public static bool IsAdmin(this ClaimsPrincipal user) => user.IsInRole(Role.Admin);
}
