using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages.Messages;

// Requires sign-in (AuthorizeFolder("/Messages") in Program.cs).
public class IndexModel : KtPageModel
{
    public IndexModel(AppDbContext db) : base(db)
    {
    }

    public record Conversation(User Other, Message Last, int Unread);

    public List<Conversation> Conversations { get; private set; } = new List<Conversation>();

    // searching for someone to message (/Messages?search=maria)
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    public List<User> SearchResults { get; private set; } = new List<User>();

    public async Task OnGetAsync()
    {
        int me = CurrentUserId!.Value;

        if (!string.IsNullOrWhiteSpace(Search))
            SearchResults = await FindPeopleAsync(Search, 20);

        // the latest message with each person
        var latestIds = await Db.Messages
            .Where(m => m.SenderId == me || m.RecipientId == me)
            .GroupBy(m => m.SenderId == me ? m.RecipientId : m.SenderId)
            .Select(g => g.Max(m => m.Id))
            .ToListAsync();

        var latest = await Db.Messages.AsNoTracking()
            .Include(m => m.Sender).Include(m => m.Recipient)
            .Where(m => latestIds.Contains(m.Id))
            .OrderByDescending(m => m.SentAt)
            .ToListAsync();

        // how many unread messages from each person
        var unreadBySender = await Db.Messages
            .Where(m => m.RecipientId == me && m.ReadAt == null)
            .GroupBy(m => m.SenderId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);

        foreach (var m in latest)
        {
            var other = m.SenderId == me ? m.Recipient : m.Sender;
            Conversations.Add(new Conversation(other, m, unreadBySender.GetValueOrDefault(other.Id)));
        }
    }

    // Used by the search box while you type: /Messages?handler=Search&q=mar
    // Sends back a small JSON list of people.
    public async Task<IActionResult> OnGetSearchAsync(string? q)
    {
        // need at least 2 letters, or "@" + 1 letter
        string text = (q ?? "").Trim();
        if (text.Length < 2)
            return new JsonResult(new List<object>());

        var people = await FindPeopleAsync(text, 8);
        var results = people.Select(u => new
        {
            name = u.Name,
            username = u.Username,
            school = u.School
        });
        return new JsonResult(results);
    }

    // Finds people, not including me.
    // "maria"  -> searches display names and usernames
    // "@maria" -> searches usernames only
    private Task<List<User>> FindPeopleAsync(string text, int max)
    {
        string s = text.Trim();
        int me = CurrentUserId!.Value;

        if (s.StartsWith("@"))
        {
            string username = s.Substring(1);
            return Db.Users.AsNoTracking()
                .Where(u => u.Id != me && !u.IsBanned && u.Username.Contains(username))
                .OrderBy(u => u.Username.StartsWith(username) ? 0 : 1)  // usernames that start with it come first
                .ThenBy(u => u.Username)
                .Take(max)
                .ToListAsync();
        }

        return Db.Users.AsNoTracking()
            .Where(u => u.Id != me && !u.IsBanned && (u.Name.Contains(s) || u.Username.Contains(s)))
            .OrderBy(u => u.Name.StartsWith(s) || u.Username.StartsWith(s) ? 0 : 1)  // starts with the text = first
            .ThenBy(u => u.Name)
            .Take(max)
            .ToListAsync();
    }
}
