using KapwaTuro.Data;
using KapwaTuro.Helpers;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages.Tutoring;

// Handles the session buttons: accept, decline, cancel and complete.
// You have to be logged in (see Program.cs).
public class SessionModel : KtPageModel
{
    public SessionModel(AppDbContext db) : base(db)
    {
    }

    // the page the button was on, so we can go back to it
    [BindProperty] public string? ReturnUrl { get; set; }

    public IActionResult OnGet()
    {
        return RedirectToPage("/Calendar");
    }

    // seenTime = the time the tutor saw on the page. If the student rescheduled
    // in the meantime, we don't want the tutor to accept a time they never saw.
    public async Task<IActionResult> OnPostAcceptAsync(int id, string? seenTime)
    {
        var request = await FindRequestAsync(id);
        if (request == null)
            return NotFound();
        if (!IsTutorOf(request))
            return Forbid();

        if (request.Status != RequestStatus.Pending)
            return GoBack("This request isn't pending anymore.", true);
        if (request.IsExpired)
            return GoBack("This request expired because the session time already passed.", true);
        if (seenTime != request.TimeKey)
            return GoBack("The student just changed this request. Check the new time first.", true);

        request.Status = RequestStatus.Accepted;
        TellStudent(request, "accepted your session");
        await Db.SaveChangesAsync();
        return GoBack("Request accepted! The session is now on your calendar.");
    }

    public async Task<IActionResult> OnPostDeclineAsync(int id)
    {
        var request = await FindRequestAsync(id);
        if (request == null)
            return NotFound();
        if (!IsTutorOf(request))
            return Forbid();

        if (request.Status != RequestStatus.Pending || request.IsExpired)
            return GoBack("This request isn't pending anymore.", true);

        request.Status = RequestStatus.Declined;
        TellStudent(request, "declined your session");
        await Db.SaveChangesAsync();
        return GoBack("Request declined.");
    }

    // Students can cancel pending and accepted sessions before they start.
    // Tutors can only cancel accepted ones (for pending ones they use Decline),
    // before it starts or after it ended if it didn't happen.
    public async Task<IActionResult> OnPostCancelAsync(int id)
    {
        var request = await FindRequestAsync(id);
        if (request == null)
            return NotFound();

        bool isStudent = request.StudentId == CurrentUserId;
        if (!isStudent && !IsTutorOf(request))
            return Forbid();

        bool allowed;
        if (isStudent)
            allowed = request.CanChange;
        else
            allowed = request.Status == RequestStatus.Accepted && (request.CanChange || request.HasEnded);
        if (!allowed)
            return GoBack("This session can't be cancelled right now.", true);

        bool didntHappen = request.HasEnded;
        request.Status = RequestStatus.Cancelled;

        // let the other person know
        if (isStudent)
            Db.AddNotification(request.TutorService.TutorId,
                $"{request.Student.Name} cancelled the session on {Ui.SessionTime(request)} for \"{request.TutorService.Title}\".",
                "/Tutoring/History");
        else if (didntHappen)
            TellStudent(request, "marked this past session as cancelled");
        else
            TellStudent(request, "cancelled your session");

        await Db.SaveChangesAsync();
        return GoBack("The session was cancelled.");
    }

    public async Task<IActionResult> OnPostCompleteAsync(int id)
    {
        var request = await FindRequestAsync(id);
        if (request == null)
            return NotFound();
        if (!IsTutorOf(request))
            return Forbid();

        if (!request.HasEnded)
            return GoBack("You can only complete an accepted session after it ends.", true);

        request.Status = RequestStatus.Completed;
        request.TutorService.SessionsDone++;
        TellStudent(request, "marked your session as completed. You can rate it now");
        await Db.SaveChangesAsync();
        return GoBack("Session completed. Good job!");
    }

    private Task<BookingRequest?> FindRequestAsync(int id)
    {
        return Db.BookingRequests
            .Include(r => r.Student)
            .Include(r => r.TutorService).ThenInclude(s => s.Tutor)
            .FirstOrDefaultAsync(r => r.Id == id);
    }

    private bool IsTutorOf(BookingRequest request)
    {
        return request.TutorService.TutorId == CurrentUserId;
    }

    // ex. "Maria Santos accepted your session: "Algebra" on Tue, Jan 5 ..."
    private void TellStudent(BookingRequest request, string what)
    {
        // upcoming sessions are on the service page, the rest are in the history
        string link = "/Tutoring/History";
        if (request.Status == RequestStatus.Accepted)
            link = $"/Tutoring/Details/{request.TutorServiceId}";
        else if (request.Status == RequestStatus.Completed && !request.TutorService.IsHidden)
            link = $"/Tutoring/Details/{request.TutorServiceId}#reviews";

        Db.AddNotification(request.StudentId,
            $"{request.TutorService.Tutor.Name} {what}: \"{request.TutorService.Title}\" on {Ui.SessionTime(request)}.", link);
    }

    private IActionResult GoBack(string message, bool isError = false)
    {
        Flash(message, isError);
        if (!string.IsNullOrEmpty(ReturnUrl) && Url.IsLocalUrl(ReturnUrl))
            return LocalRedirect(ReturnUrl);
        return RedirectToPage("/Calendar");
    }
}
