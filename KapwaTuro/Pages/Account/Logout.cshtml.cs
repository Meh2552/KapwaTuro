using KapwaTuro.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;

namespace KapwaTuro.Pages.Account;

public class LogoutModel : KtPageModel
{
    public LogoutModel(AppDbContext db) : base(db)
    {
    }

    public IActionResult OnGet()
    {
        return RedirectToPage("/Index");
    }

    public async Task<IActionResult> OnPostAsync()
    {
        // deletes the login cookie
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        Flash("You've been logged out. Goodbye!");
        return RedirectToPage("/Index");
    }
}
