using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages.Tutoring;

// "My tutoring": the services I posted and the sessions in them that need attention.
// You have to be logged in (see Program.cs).
public class MineModel : KtPageModel
{
    public MineModel(AppDbContext db) : base(db)
    {
    }

    public List<TutorService> Services { get; private set; } = new List<TutorService>();

    public async Task OnGetAsync()
    {
        Services = await Db.TutorServices.AsNoTracking()
            .Include(s => s.Requests).ThenInclude(r => r.Student)
            .Where(s => s.TutorId == CurrentUserId && !s.IsHidden)
            .ToListAsync();

        // services with pending requests go first
        Services = Services
            .OrderByDescending(s => Pending(s).Count)
            .ThenByDescending(s => s.CreatedAt)
            .ToList();
    }

    // waiting for me to accept or decline
    public List<BookingRequest> Pending(TutorService s)
    {
        return s.Requests
            .Where(r => r.Status == RequestStatus.Pending && !r.IsExpired)
            .OrderBy(r => r.SessionDate)
            .ToList();
    }

    // accepted sessions, including ones that ended but aren't marked yet (until they expire)
    public List<BookingRequest> Accepted(TutorService s)
    {
        return s.Requests
            .Where(r => r.Status == RequestStatus.Accepted && !r.IsExpired)
            .OrderBy(r => r.SessionDate)
            .ToList();
    }
}
