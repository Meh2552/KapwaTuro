using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages.Tutoring;

// Old sessions: completed, cancelled, declined, expired, and accepted ones that already started.
// You have to be logged in (see Program.cs).
public class HistoryModel : KtPageModel
{
    public HistoryModel(AppDbContext db) : base(db)
    {
    }

    // "student", "tutor" or empty for both
    [BindProperty(SupportsGet = true)] public string? Show { get; set; }

    public List<BookingRequest> Sessions { get; private set; } = new List<BookingRequest>();
    public List<int> ReviewedServiceIds { get; private set; } = new List<int>();   // services I already reviewed

    public async Task OnGetAsync()
    {
        int me = CurrentUserId!.Value;

        var query = Db.BookingRequests.AsNoTracking()
            .Include(r => r.Student)
            .Include(r => r.TutorService).ThenInclude(s => s.Tutor)
            .Where(r => r.Status == RequestStatus.Completed
                        || r.Status == RequestStatus.Cancelled
                        || r.Status == RequestStatus.Declined
                        || r.SessionDate <= DateTime.Now);

        if (Show == "student")
            query = query.Where(r => r.StudentId == me);
        else if (Show == "tutor")
            query = query.Where(r => r.TutorService.TutorId == me);
        else
            query = query.Where(r => r.StudentId == me || r.TutorService.TutorId == me);

        // newest first, only the latest 100
        Sessions = await query.OrderByDescending(r => r.SessionDate).Take(100).ToListAsync();
        ReviewedServiceIds = await Db.Reviews.Where(r => r.StudentId == me).Select(r => r.TutorServiceId).ToListAsync();
    }

    public bool IAmTutor(BookingRequest r)
    {
        return r.TutorService.TutorId == CurrentUserId;
    }
}
