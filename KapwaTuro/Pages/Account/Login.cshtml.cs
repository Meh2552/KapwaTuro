using System.ComponentModel.DataAnnotations;
using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace KapwaTuro.Pages.Account;

public class LoginModel : KtPageModel
{
    public LoginModel(AppDbContext db) : base(db)
    {
    }

    [BindProperty] public LoginInput Input { get; set; } = new LoginInput();
    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }

    public IActionResult OnGet()
    {
        if (CurrentUser != null)
            return LocalRedirect(GetReturnUrl());
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
            return Page();

        // "@juan" works too, because that's how usernames look on the site
        var user = await Db.FindByUsernameAsync(Input.Username.Trim().TrimStart('@'));

        // check the password against the hash saved in the database
        bool passwordOk = false;
        if (user != null)
        {
            var hasher = new PasswordHasher<User>();
            var result = hasher.VerifyHashedPassword(user, user.PasswordHash, Input.Password);
            passwordOk = result != PasswordVerificationResult.Failed;
        }

        if (user == null || !passwordOk)
        {
            ModelState.AddModelError(string.Empty, "Wrong username or password. Use your username (like juan), not your display name.");
            return Page();
        }

        if (user.IsBanned)
        {
            ModelState.AddModelError(string.Empty, "This account was banned by an admin.");
            return Page();
        }

        await LogInAsync(user, Input.RememberMe);
        Flash($"Welcome back, {user.Name.Split(' ')[0]}!");
        return LocalRedirect(GetReturnUrl());
    }

    // only go back to pages on our own site
    private string GetReturnUrl()
    {
        if (!string.IsNullOrEmpty(ReturnUrl) && Url.IsLocalUrl(ReturnUrl))
            return ReturnUrl;
        return "/";
    }

    public class LoginInput
    {
        [Required(ErrorMessage = "Enter your username.")]
        [Display(Name = "Username")]
        public string Username { get; set; } = "";

        [Required(ErrorMessage = "Enter your password.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = "";

        [Display(Name = "Keep me logged in")]
        public bool RememberMe { get; set; } = true;
    }
}
