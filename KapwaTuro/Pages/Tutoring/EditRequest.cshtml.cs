using KapwaTuro.Data;
using KapwaTuro.Helpers;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages.Tutoring;

// The student can edit the message or reschedule a session that hasn't started yet.
// Changing the time or length sends it back to Pending so the tutor has to approve it again.
public class EditRequestModel : KtPageModel
{
    public EditRequestModel(AppDbContext db) : base(db)
    {
    }

    public BookingRequest Session { get; private set; } = null!;
    public BookingFields Fields { get; private set; } = new BookingFields();

    [BindProperty] public BookingInput Booking { get; set; } = new BookingInput();

    public async Task<IActionResult> OnGetAsync(int id)
    {
        IActionResult? problem = await LoadAsync(id);
        if (problem != null)
            return problem;

        // fill in the form with what they picked before
        Booking.Message = Session.Message;
        Booking.SessionDate = Session.SessionDate;
        Booking.DurationMinutes = Session.DurationMinutes;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id)
    {
        IActionResult? problem = await LoadAsync(id);
        if (problem != null)
            return problem;

        bool timeChanged = Booking.SessionDate != Session.SessionDate
                           || Booking.DurationMinutes != Session.DurationMinutes;

        if (timeChanged && Booking.SessionDate != null)
        {
            string? error = await BookingRules.CheckTimeAsync(Db, Session.TutorService.TutorId,
                Session.StudentId, Booking.SessionDate.Value, Booking.DurationMinutes, Session.Id);
            if (error != null)
                ModelState.AddModelError("Booking.SessionDate", error);
        }

        if (!ModelState.IsValid)
            return Page();

        Session.Message = Booking.Message.Trim();
        if (timeChanged)
        {
            Session.SessionDate = Booking.SessionDate!.Value;
            Session.DurationMinutes = Booking.DurationMinutes;
            Session.Status = RequestStatus.Pending;
            Db.AddNotification(Session.TutorService.TutorId,
                $"{Session.Student.Name} rescheduled \"{Session.TutorService.Title}\" to {Ui.SessionTime(Session)}. It needs your approval.",
                "/Tutoring/Mine");
        }
        await Db.SaveChangesAsync();

        if (timeChanged)
            Flash($"Rescheduled to {Ui.SessionTime(Session)}. Waiting for the tutor to approve it.");
        else
            Flash("Your message was updated.");
        return RedirectToPage("/Tutoring/Details", new { id = Session.TutorServiceId });
    }

    // returns null if everything is ok
    private async Task<IActionResult?> LoadAsync(int id)
    {
        var session = await Db.BookingRequests
            .Include(r => r.Student)
            .Include(r => r.TutorService).ThenInclude(s => s.Tutor)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (session == null)
            return NotFound();
        if (session.StudentId != CurrentUserId)
            return Forbid();
        if (!session.CanChange)
        {
            Flash("This session can't be changed anymore.", true);
            return RedirectToPage("/Tutoring/History");
        }

        Session = session;
        Fields.Booking = Booking;
        Fields.Rate = session.TutorService.Rate;
        Fields.Availability = session.TutorService.Availability;
        Fields.BusyTimesJson = await BookingRules.GetBusyTimesJsonAsync(Db, session.TutorService.TutorId, session.Id);
        return null;
    }
}
