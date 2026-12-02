using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages;

// Shows the logged in user's tutoring sessions on a month calendar.
// You have to be logged in (see Program.cs).
public class CalendarModel : KtPageModel
{
    public CalendarModel(AppDbContext db) : base(db)
    {
    }

    [BindProperty(SupportsGet = true)] public int? Year { get; set; }
    [BindProperty(SupportsGet = true)] public int? Month { get; set; }

    public DateTime FirstOfMonth { get; private set; }
    public DateTime GridStart { get; private set; }   // the Sunday the calendar starts on
    public int Weeks { get; private set; }            // how many rows the calendar has

    // all sessions that show up on the calendar (pending, accepted and completed)
    public List<BookingRequest> Sessions { get; private set; } = new List<BookingRequest>();
    public List<BookingRequest> Upcoming { get; private set; } = new List<BookingRequest>();

    public async Task OnGetAsync()
    {
        // default to this month
        int year = Year ?? DateTime.Today.Year;
        int month = Month ?? DateTime.Today.Month;
        if (month < 1 || month > 12 || year < 2000 || year > 2100)
        {
            year = DateTime.Today.Year;
            month = DateTime.Today.Month;
        }
        FirstOfMonth = new DateTime(year, month, 1);

        // the calendar starts on the Sunday before the 1st
        GridStart = FirstOfMonth.AddDays(-(int)FirstOfMonth.DayOfWeek);
        int daysShown = (int)FirstOfMonth.DayOfWeek + DateTime.DaysInMonth(year, month);
        Weeks = (int)Math.Ceiling(daysShown / 7.0);
        DateTime gridEnd = GridStart.AddDays(Weeks * 7);

        int me = CurrentUserId!.Value;

        Sessions = await MySessions(me)
            .Where(r => r.SessionDate >= GridStart && r.SessionDate < gridEnd)
            .OrderBy(r => r.SessionDate)
            .ToListAsync();

        Upcoming = await MySessions(me)
            .Where(r => r.SessionDate >= DateTime.Now)
            .OrderBy(r => r.SessionDate)
            .Take(5)
            .ToListAsync();
    }

    // sessions where I am the student or the tutor
    private IQueryable<BookingRequest> MySessions(int me)
    {
        return Db.BookingRequests.AsNoTracking()
            .Include(r => r.Student)
            .Include(r => r.TutorService).ThenInclude(s => s.Tutor)
            .Where(r => (r.StudentId == me || r.TutorService.TutorId == me)
                        && (r.Status == RequestStatus.Accepted
                            || r.Status == RequestStatus.Completed
                            || (r.Status == RequestStatus.Pending && r.SessionDate > DateTime.Now)));
    }

    public List<BookingRequest> SessionsOn(DateTime day)
    {
        return Sessions.Where(s => s.SessionDate.Date == day.Date).ToList();
    }

    public bool IAmTutor(BookingRequest r)
    {
        return r.TutorService.TutorId == CurrentUserId;
    }

    // the other person in the session
    public User OtherPerson(BookingRequest r)
    {
        if (IAmTutor(r))
            return r.Student;
        return r.TutorService.Tutor;
    }
}
