using System.Security.Claims;
using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Helpers;

// Things about the login cookie that are used in more than one place
public static class LoginCookie
{
    // what we save in the cookie: the user's id, username and role
    public static ClaimsPrincipal MakePrincipal(User user)
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Role, user.Role)
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return new ClaimsPrincipal(identity);
    }

    // Runs on every request of a logged in user (see Program.cs).
    // Checks the cookie against the database, because the cookie can be old.
    public static async Task CheckAsync(CookieValidatePrincipalContext context)
    {
        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();

        User? user = null;
        string? id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (int.TryParse(id, out int userId))
            user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);

        // the account is gone or banned (or the id belongs to someone else now), so log them out
        if (user == null || user.IsBanned || user.Username != context.Principal?.Identity?.Name)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }

        // their role was changed by an admin, so update the cookie
        if (!context.Principal.IsInRole(user.Role))
        {
            context.ReplacePrincipal(MakePrincipal(user));
            context.ShouldRenew = true;
        }
    }
}
