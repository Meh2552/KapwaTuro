using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages;

public class ProfileModel : KtPageModel
{
    public ProfileModel(AppDbContext db) : base(db)
    {
    }

    public User Profile { get; private set; } = null!;
    public List<Question> Questions { get; private set; } = new List<Question>();
    public List<Answer> Answers { get; private set; } = new List<Answer>();
    public List<TutorService> Services { get; private set; } = new List<TutorService>();
    public List<BookingRequest> MyRequests { get; private set; } = new List<BookingRequest>();

    public bool ProfileIsModerator => Profile.Role == Roles.Moderator;
    public bool ProfileIsAdmin => Profile.Role == Roles.Admin;
    public bool IsMe => CurrentUserId != null && CurrentUserId == Profile.Id;
    public int BestAnswers => Answers.Count(a => a.IsBest);

    public async Task<IActionResult> OnGetAsync(string? name)
    {
        // no name in the url = show my own profile
        if (name == null)
            name = CurrentUser;
        if (name == null)
            return RedirectToLogin();

        var user = await Db.FindByUsernameAsync(name);
        if (user == null)
            return NotFound();

        Profile = user;

        Questions = await Db.QuestionCards()
            .Where(q => q.AuthorId == user.Id)
            .OrderByDescending(q => q.CreatedAt)
            .ToListAsync();

        Answers = await Db.Answers.AsNoTracking()
            .Include(a => a.Question)
            .Include(a => a.Votes)
            .Where(a => a.AuthorId == user.Id)
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();

        Services = await Db.TutorServices.AsNoTracking()
            .Include(s => s.Tutor)
            .Include(s => s.Requests)
            .Where(s => s.TutorId == user.Id && !s.IsHidden)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync();

        // only show booking requests on your own profile
        if (IsMe)
        {
            MyRequests = await Db.BookingRequests.AsNoTracking()
                .Include(r => r.TutorService).ThenInclude(s => s.Tutor)
                .Where(r => r.StudentId == user.Id)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();
        }
        return Page();
    }

    // Admins can make other users moderators (or remove it).
    // The change works right away (see Helpers/LoginCookie.cs).
    public async Task<IActionResult> OnPostToggleModeratorAsync(string name)
    {
        if (!IsAdmin)
            return Forbid();

        var user = await Db.FindByUsernameAsync(name);
        if (user == null)
            return NotFound();

        if (user.Role == Roles.Admin)
        {
            Flash("You can't change another admin's role.", isError: true);
            return RedirectToPage(new { name });
        }

        if (user.Role == Roles.Moderator)
        {
            user.Role = Roles.Student;
            Flash($"{user.Name} is no longer a moderator.");
        }
        else
        {
            user.Role = Roles.Moderator;
            Flash($"{user.Name} is now a moderator.");
        }
        await Db.SaveChangesAsync();

        return RedirectToPage(new { name });
    }

    // Admins can make another user an admin.
    // This can't be undone on the website (admins can't change other admins),
    // so to remove an admin you have to change their Role in the database.
    public async Task<IActionResult> OnPostMakeAdminAsync(string name)
    {
        if (!IsAdmin)
            return Forbid();

        var user = await Db.FindByUsernameAsync(name);
        if (user == null)
            return NotFound();

        if (user.Role == Roles.Admin)
        {
            Flash($"{user.Name} is already an admin.", isError: true);
            return RedirectToPage(new { name });
        }

        // admins can't be banned, so a banned user can't become one
        if (user.IsBanned)
        {
            Flash("Unban this user first.", isError: true);
            return RedirectToPage(new { name });
        }

        user.Role = Roles.Admin;
        await Db.SaveChangesAsync();

        Flash($"{user.Name} is now an admin.");
        return RedirectToPage(new { name });
    }
}
