using System.ComponentModel.DataAnnotations;
using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages.Messages;

// Requires sign-in (AuthorizeFolder("/Messages") in Program.cs).
public class ThreadModel(AppDbContext db) : KtPageModel(db)
{
    private const int MaxShown = 200;

    public User Other { get; private set; } = default!;
    public List<Message> Messages { get; private set; } = [];

    [BindProperty]
    [Required(ErrorMessage = "Write a message first.")]
    [StringLength(2000, ErrorMessage = "Messages can be up to 2,000 characters.")]
    public string NewMessage { get; set; } = "";

    public async Task<IActionResult> OnGetAsync(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return RedirectToPage("/Messages/Index");

        var other = await Db.FindByUsernameAsync(name.Trim());
        if (other is null)
        {
            Flash($"No member with the username \"{name.Trim()}\" was found.", isError: true);
            return RedirectToPage("/Messages/Index");
        }
        if (other.Id == CurrentUserId) return RedirectToPage("/Messages/Index");

        // Opening the conversation marks incoming messages as read.
        await Db.Messages
            .Where(m => m.SenderId == other.Id && m.RecipientId == CurrentUserId && m.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.ReadAt, DateTime.Now));

        await LoadAsync(other);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string? name)
    {
        var other = string.IsNullOrWhiteSpace(name) ? null : await Db.FindByUsernameAsync(name.Trim());
        if (other is null) return NotFound();
        if (other.Id == CurrentUserId) return RedirectToPage("/Messages/Index");

        NewMessage = NewMessage?.Trim() ?? "";
        if (NewMessage.Length == 0) ModelState.AddModelError(nameof(NewMessage), "Write a message first.");
        if (!ModelState.IsValid)
        {
            await LoadAsync(other);
            return Page();
        }

        Db.Messages.Add(new Message { SenderId = CurrentUserId!.Value, RecipientId = other.Id, Body = NewMessage });
        await Db.SaveChangesAsync();
        return Redirect($"{Url.Page("/Messages/Thread", new { name = other.Username })}#latest");
    }

    private async Task LoadAsync(User other)
    {
        Other = other;
        int me = CurrentUserId!.Value;
        Messages = await Db.Messages.AsNoTracking()
            .Where(m => (m.SenderId == me && m.RecipientId == other.Id) || (m.SenderId == other.Id && m.RecipientId == me))
            .OrderByDescending(m => m.SentAt).Take(MaxShown)
            .ToListAsync();
        Messages.Reverse(); // oldest first for display
    }
}
