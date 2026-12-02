using System.Security.Claims;
using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace KapwaTuro.Pages;

// All our pages inherit from this so they can use the database and know who is logged in.
public abstract class KtPageModel : PageModel
{
    protected AppDbContext Db { get; }

    protected KtPageModel(AppDbContext db)
    {
        Db = db;
    }

    // username of the logged in user (null if not logged in)
    public string? CurrentUser
    {
        get
        {
            if (User.Identity != null && User.Identity.IsAuthenticated)
                return User.Identity.Name;
            return null;
        }
    }

    // id of the logged in user (null if not logged in)
    public int? CurrentUserId
    {
        get
        {
            string? id = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (id == null)
                return null;
            return int.Parse(id);
        }
    }

    // admins can also do everything moderators can
    public bool IsModerator => User.IsInRole(Roles.Moderator) || User.IsInRole(Roles.Admin);

    public bool IsAdmin => User.IsInRole(Roles.Admin);

    // Saves the user's id, username and role in the login cookie
    protected async Task LogInAsync(User user, bool rememberMe)
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Role, user.Role)
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = rememberMe });
    }

    protected IActionResult RedirectToLogin()
    {
        // after a POST go back to the page itself, not the handler url
        string returnUrl;
        if (HttpMethods.IsGet(Request.Method))
            returnUrl = Request.Path + Request.QueryString;
        else
            returnUrl = Request.Path.ToString();
        return RedirectToPage("/Account/Login", new { returnUrl });
    }

    // shows a green (or red) message at the top of the next page
    protected void Flash(string message, bool isError = false)
    {
        TempData["Status"] = message;
        TempData["StatusType"] = isError ? "error" : "success";
    }
}
