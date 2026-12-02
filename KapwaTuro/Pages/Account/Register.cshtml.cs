using System.ComponentModel.DataAnnotations;
using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages.Account;

public class RegisterModel : KtPageModel
{
    public RegisterModel(AppDbContext db) : base(db)
    {
    }

    [BindProperty] public RegisterInput Input { get; set; } = new RegisterInput();
    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }

    public IActionResult OnGet()
    {
        if (CurrentUser != null)
            return LocalRedirect(GetReturnUrl());
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!Input.AcceptRules)
            ModelState.AddModelError("Input.AcceptRules", "Please agree to the community rules.");
        if (!ModelState.IsValid)
            return Page();

        string username = Input.Username.Trim();
        if (await Db.Users.AnyAsync(u => u.Username == username))
        {
            ModelState.AddModelError("Input.Username", "That username is already taken. Try another one.");
            return Page();
        }

        var user = new User
        {
            Username = username,
            Name = Input.Name.Trim(),
            School = Input.School?.Trim() ?? "",
            Role = Roles.Student,
            JoinedAt = DateTime.Now
        };
        // never save the real password, only the hash
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, Input.Password);

        Db.Users.Add(user);
        await Db.SaveChangesAsync();

        await LogInAsync(user, true);
        Flash("Welcome to KapwaTuro! Ask your first question or help a fellow student.");
        return LocalRedirect(GetReturnUrl());
    }

    private string GetReturnUrl()
    {
        if (!string.IsNullOrEmpty(ReturnUrl) && Url.IsLocalUrl(ReturnUrl))
            return ReturnUrl;
        return "/";
    }

    public class RegisterInput
    {
        [Required(ErrorMessage = "Choose a username.")]
        [StringLength(20, MinimumLength = 3, ErrorMessage = "Your username should be 3–20 characters.")]
        [RegularExpression(@"^[a-zA-Z0-9_.]+$", ErrorMessage = "Use letters, numbers, _ and . only (no spaces).")]
        [Display(Name = "Username")]
        public string Username { get; set; } = "";

        [Required(ErrorMessage = "Choose a display name.")]
        [StringLength(40, MinimumLength = 3, ErrorMessage = "Your name should be 3–40 characters.")]
        // letters (including ñ and accents like é), numbers, spaces and . ' _ -
        [RegularExpression(@"^[a-zA-ZñÑáéíóúÁÉÍÓÚ0-9 .'_-]+$", ErrorMessage = "Use letters, numbers, spaces, and . ' _ - only.")]
        [Display(Name = "Display name")]
        public string Name { get; set; } = "";

        [StringLength(80)]
        [Display(Name = "School (optional)")]
        public string? School { get; set; }

        [Required(ErrorMessage = "Create a password.")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Use at least 6 characters.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = "";

        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "The passwords don't match.")]
        [Display(Name = "Confirm password")]
        public string ConfirmPassword { get; set; } = "";

        [Display(Name = "I'll be respectful, won't share exam answers during tests, and will help others learn.")]
        public bool AcceptRules { get; set; }
    }
}
