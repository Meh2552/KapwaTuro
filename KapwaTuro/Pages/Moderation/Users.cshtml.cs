using KapwaTuro.Data;
using KapwaTuro.Helpers;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages.Moderation;

// Admins can look up users and ban them here. Moderators can't open this page.
public class UsersModel : KtPageModel
{
    public UsersModel(AppDbContext db) : base(db)
    {
    }

    public const int UsersPerPage = 20;

    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string? Filter { get; set; }   // a role, or "Banned"
    [BindProperty(SupportsGet = true)] public int PageNumber { get; set; } = 1;

    public List<User> Users { get; private set; } = new List<User>();
    public int MatchCount { get; private set; }
    public int TotalPages { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!IsAdmin)
            return Forbid();

        var query = Db.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(Search))
        {
            string s = Search.Trim();
            if (s.StartsWith("@"))
            {
                // "@maria" searches usernames only
                string username = s.Substring(1);
                query = query.Where(u => u.Username.Contains(username));
            }
            else
            {
                query = query.Where(u => u.Name.Contains(s) || u.Username.Contains(s) || u.School.Contains(s));
            }
        }

        if (Filter == "Banned")
            query = query.Where(u => u.IsBanned);
        else if (!string.IsNullOrEmpty(Filter))
            query = query.Where(u => u.Role == Filter);

        // pages
        MatchCount = await query.CountAsync();
        TotalPages = (int)Math.Ceiling(MatchCount / (double)UsersPerPage);
        if (TotalPages < 1)
            TotalPages = 1;
        if (PageNumber < 1)
            PageNumber = 1;
        if (PageNumber > TotalPages)
            PageNumber = TotalPages;

        Users = await query
            .OrderBy(u => u.Name).ThenBy(u => u.Id)
            .Skip((PageNumber - 1) * UsersPerPage)
            .Take(UsersPerPage)
            .ToListAsync();
        return Page();
    }

    // The Ban / Unban button (also used on the profile page)
    public async Task<IActionResult> OnPostToggleBanAsync(int id, string? returnUrl)
    {
        if (!IsAdmin)
            return Forbid();

        var user = await Db.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (user == null)
            return NotFound();

        if (user.IsBanned)
        {
            user.IsBanned = false;
            Flash($"{user.Name} can log in again.");
        }
        else if (user.Role == Roles.Admin)
        {
            Flash("You can't ban an admin.", true);
        }
        else
        {
            user.IsBanned = true; // LoginCookie.cs logs them out on their next click
            await CancelSessionsAsync(user);
            Flash($"{user.Name} was banned. Their upcoming sessions were cancelled.");
        }
        await Db.SaveChangesAsync();

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);
        return RedirectToPage();
    }

    // a banned user can't show up, so cancel their upcoming sessions and tell the other person
    private async Task CancelSessionsAsync(User user)
    {
        var sessions = await Db.BookingRequests
            .Include(r => r.TutorService)
            .Where(r => (r.StudentId == user.Id || r.TutorService.TutorId == user.Id)
                        && (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Accepted)
                        && r.SessionDate > DateTime.Now)
            .ToListAsync();

        foreach (var session in sessions)
        {
            session.Status = RequestStatus.Cancelled;

            int otherId = session.StudentId;
            if (session.StudentId == user.Id)
                otherId = session.TutorService.TutorId;

            Db.AddNotification(otherId,
                $"Your session with {user.Name} on {Ui.SessionTime(session)} was cancelled because their account isn't available anymore.",
                "/Tutoring/History");
        }
    }
}
