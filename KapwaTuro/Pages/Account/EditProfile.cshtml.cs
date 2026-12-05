using System.ComponentModel.DataAnnotations;
using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages.Account;

// Change your display name, school or password. You have to be logged in (see Program.cs).
// The username can't be changed because it's in every profile link.
public class EditProfileModel : KtPageModel
{
    public EditProfileModel(AppDbContext db) : base(db)
    {
    }

    public string Username { get; private set; } = "";

    // The page has two forms. Each handler only reads (and checks) its own form,
    // so filling in one form doesn't complain about the other one.
    public ProfileInput Profile { get; set; } = new ProfileInput();
    public PasswordInput Passwords { get; set; } = new PasswordInput();

    public async Task<IActionResult> OnGetAsync()
    {
        var me = await Db.Users.AsNoTracking().FirstAsync(u => u.Id == CurrentUserId);
        Username = me.Username;
        Profile.Name = me.Name;
        Profile.School = me.School;
        return Page();
    }

    public async Task<IActionResult> OnPostProfileAsync([Bind(Prefix = "Profile")] ProfileInput input)
    {
        var me = await Db.Users.FirstAsync(u => u.Id == CurrentUserId);
        Username = me.Username;
        Profile = input;

        if (!ModelState.IsValid)
            return Page();

        me.Name = Profile.Name.Trim();
        me.School = Profile.School?.Trim() ?? "";
        await Db.SaveChangesAsync();

        Flash("Your profile was updated.");
        return RedirectToPage("/Profile", new { name = me.Username });
    }

    public async Task<IActionResult> OnPostPasswordAsync([Bind(Prefix = "Passwords")] PasswordInput input)
    {
        var me = await Db.Users.FirstAsync(u => u.Id == CurrentUserId);
        Username = me.Username;
        Profile.Name = me.Name;
        Profile.School = me.School;
        Passwords = input;

        var hasher = new PasswordHasher<User>();
        if (ModelState.IsValid)
        {
            var check = hasher.VerifyHashedPassword(me, me.PasswordHash, Passwords.Current);
            if (check == PasswordVerificationResult.Failed)
                ModelState.AddModelError("Passwords.Current", "That's not your current password.");
        }
        if (!ModelState.IsValid)
            return Page();

        // never save the real password, only the hash
        me.PasswordHash = hasher.HashPassword(me, Passwords.New);
        await Db.SaveChangesAsync();

        Flash("Your password was changed.");
        return RedirectToPage();
    }

    public class ProfileInput
    {
        [Required(ErrorMessage = "Choose a display name.")]
        [StringLength(40, MinimumLength = 3, ErrorMessage = "Your name should be 3–40 characters.")]
        [RegularExpression(@"^[a-zA-ZñÑáéíóúÁÉÍÓÚ0-9 .'_-]+$", ErrorMessage = "Use letters, numbers, spaces, and . ' _ - only.")]
        [Display(Name = "Display name")]
        public string Name { get; set; } = "";

        [StringLength(80)]
        [Display(Name = "School (optional)")]
        public string? School { get; set; }
    }

    public class PasswordInput
    {
        [Required(ErrorMessage = "Type your current password.")]
        [DataType(DataType.Password)]
        [Display(Name = "Current password")]
        public string Current { get; set; } = "";

        [Required(ErrorMessage = "Type a new password.")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Use at least 6 characters.")]
        [DataType(DataType.Password)]
        [Display(Name = "New password")]
        public string New { get; set; } = "";

        [DataType(DataType.Password)]
        [Compare(nameof(New), ErrorMessage = "The passwords don't match.")]
        [Display(Name = "Type the new password again")]
        public string Confirm { get; set; } = "";
    }
}
