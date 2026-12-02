using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using KapwaTuro.Data;
using KapwaTuro.Helpers;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages.Tutoring;

public class DetailsModel : KtPageModel
{
    public DetailsModel(AppDbContext db) : base(db)
    {
    }

    public TutorService Service { get; private set; } = null!;
    public List<TutorService> MoreFromTutor { get; private set; } = new List<TutorService>();

    // the tutor's booked sessions as [start, end] pairs, as JSON for the calendar picker
    public string BusyTimesJson { get; private set; } = "[]";

    public bool IsOwner => CurrentUserId != null && CurrentUserId == Service.TutorId;
    public bool CanDelete => IsOwner || IsModerator;

    // the logged in student's latest request for this service (or null)
    public BookingRequest? MyRequest
    {
        get
        {
            if (CurrentUserId == null)
                return null;
            return Service.Requests
                .Where(r => r.StudentId == CurrentUserId)
                .OrderByDescending(r => r.CreatedAt)
                .FirstOrDefault();
        }
    }

    [BindProperty] public BookingInput Booking { get; set; } = new BookingInput();

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (!await LoadAsync(id))
            return NotFound();
        return Page();
    }

    public async Task<IActionResult> OnPostRequestAsync(int id)
    {
        if (CurrentUserId == null)
            return RedirectToLogin();
        if (!await LoadAsync(id))
            return NotFound();

        if (IsOwner)
            ModelState.AddModelError(string.Empty, "You can't book your own tutoring service.");
        else if (MyRequest != null && MyRequest.Status == RequestStatus.Pending && !MyRequest.IsExpired)
            ModelState.AddModelError(string.Empty, "You already have a pending request for this service.");

        // check the date and time from the calendar
        if (Booking.SessionDate != null)
        {
            string? error = await CheckSessionDateAsync(Booking.SessionDate.Value, Booking.DurationMinutes);
            if (error != null)
                ModelState.AddModelError("Booking.SessionDate", error);
        }

        if (!ModelState.IsValid)
            return Page();

        var request = new BookingRequest
        {
            TutorServiceId = id,
            StudentId = CurrentUserId.Value,
            Message = Booking.Message.Trim(),
            SessionDate = Booking.SessionDate!.Value,
            DurationMinutes = Booking.DurationMinutes
        };
        Db.BookingRequests.Add(request);
        await Db.SaveChangesAsync();

        Flash($"Request sent for {Ui.SessionTime(request)}! {Service.Tutor.Name.Split(' ')[0]} will get back to you soon.");
        return RedirectToPage(new { id });
    }

    // returns an error message, or null if the date is ok
    private async Task<string?> CheckSessionDateAsync(DateTime start, int minutes)
    {
        if (minutes % SessionHours.LengthStep != 0)
            return $"Session length has to be in {SessionHours.LengthStep} minute steps.";

        DateTime end = start.AddMinutes(minutes);

        DateTime earliest = start.Date.AddHours(SessionHours.StartHour);
        DateTime latestEnd = start.Date.AddHours(SessionHours.EndHour);

        if (start.Second != 0 || start.Minute % SessionHours.MinuteStep != 0)
            return $"Pick a start time in {SessionHours.MinuteStep} minute steps (like 10:00 or 10:05).";
        if (start < earliest)
            return $"Sessions can start at {earliest:h:mm tt} at the earliest.";
        if (end > latestEnd)
            return $"Sessions have to end by {latestEnd:h:mm tt}. Pick an earlier time or a shorter session.";
        if (start <= DateTime.Now)
            return "That time has already passed. Pick a later time.";
        if (start.Date > DateTime.Today.AddDays(SessionHours.DaysAhead))
            return $"You can only book up to {SessionHours.DaysAhead} days ahead.";

        // get the other sessions on that day, then check if any of them overlap.
        // two sessions overlap if one starts before the other one ends.
        var sameDay = await Db.BookingRequests
            .Include(r => r.TutorService)
            .Where(r => r.SessionDate >= start.Date && r.SessionDate < start.Date.AddDays(1)
                        && r.Status != RequestStatus.Declined
                        && (r.TutorService.TutorId == Service.TutorId || r.StudentId == CurrentUserId))
            .ToListAsync();

        foreach (var other in sameDay)
        {
            bool overlaps = other.SessionDate < end && start < other.SessionEnd;
            if (!overlaps)
                continue;

            if (other.TutorService.TutorId == Service.TutorId)
                return "Sorry, the tutor is already booked during part of that time. Please pick another time.";
            return "You already have another session during that time.";
        }

        return null;
    }

    public async Task<IActionResult> OnPostRespondAsync(int id, int requestId, bool accept)
    {
        if (CurrentUserId == null)
            return RedirectToLogin();

        var request = await Db.BookingRequests
            .Include(r => r.TutorService)
            .FirstOrDefaultAsync(r => r.Id == requestId && r.TutorServiceId == id);

        string? error = null;
        if (request == null)
            error = "That request no longer exists.";
        else if (request.TutorService.TutorId != CurrentUserId)
            error = "Only the tutor can respond to requests.";
        else if (request.Status != RequestStatus.Pending)
            error = "You already responded to this request.";
        else if (request.IsExpired)
            error = "This request expired because the session time already passed.";

        if (error != null)
        {
            Flash(error, true);
            return RedirectToPage(new { id });
        }

        if (accept)
        {
            request!.Status = RequestStatus.Accepted;
            request.TutorService.SessionsDone++;
            Flash("Request accepted! The session is now on your calendar.");
        }
        else
        {
            request!.Status = RequestStatus.Declined;
            Flash("Request declined.");
        }
        await Db.SaveChangesAsync();

        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        if (CurrentUserId == null)
            return RedirectToLogin();

        var service = await Db.TutorServices.FirstOrDefaultAsync(s => s.Id == id);
        if (service == null)
            return RedirectToPage("/Tutoring/Index");

        bool isOwner = service.TutorId == CurrentUserId;
        if (!isOwner && !IsModerator)
            return Forbid();

        Db.TutorServices.Remove(service); // booking requests get deleted too (cascade)
        await Db.SaveChangesAsync();

        if (isOwner)
            Flash("Your tutoring service was deleted.");
        else
            Flash($"Tutoring service \"{service.Title}\" was removed by a moderator.");
        return RedirectToPage("/Tutoring/Index");
    }

    private async Task<bool> LoadAsync(int id)
    {
        var s = await Db.TutorServices.AsNoTracking()
            .Include(x => x.Tutor)
            .Include(x => x.Requests).ThenInclude(r => r.Student)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id);
        if (s == null)
            return false;

        Service = s;
        MoreFromTutor = await Db.ServiceCards().Where(x => x.TutorId == s.TutorId && x.Id != id).ToListAsync();

        // all upcoming sessions of this tutor (any of their services) so the calendar can grey them out
        var sessions = await Db.BookingRequests
            .Where(r => r.TutorService.TutorId == s.TutorId
                        && r.Status != RequestStatus.Declined
                        && r.SessionDate >= DateTime.Today)
            .ToListAsync();

        // ex. [["2026-11-22T10:15", "2026-11-22T12:15"], ...]
        var busy = new List<string[]>();
        foreach (var session in sessions)
        {
            busy.Add(new[]
            {
                session.SessionDate.ToString("yyyy-MM-ddTHH:mm"),
                session.SessionEnd.ToString("yyyy-MM-ddTHH:mm")
            });
        }
        BusyTimesJson = JsonSerializer.Serialize(busy);

        return true;
    }

    public class BookingInput
    {
        [Required(ErrorMessage = "Tell the tutor what you need help with.")]
        [StringLength(1000, MinimumLength = 10, ErrorMessage = "Write at least 10 characters.")]
        [Display(Name = "What do you need help with?")]
        public string Message { get; set; } = "";

        [Required(ErrorMessage = "Pick a date and time on the calendar.")]
        [Display(Name = "Pick a date and time")]
        public DateTime? SessionDate { get; set; }

        [Range(SessionHours.MinLength, SessionHours.MaxLength, ErrorMessage = "Sessions can be 30 minutes to 6 hours.")]
        [Display(Name = "How long?")]
        public int DurationMinutes { get; set; } = 60;
    }
}
