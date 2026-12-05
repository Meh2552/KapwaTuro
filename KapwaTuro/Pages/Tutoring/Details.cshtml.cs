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

    // what the booking form partial needs
    public BookingFields Fields { get; private set; } = new BookingFields();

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

    // my sessions here that haven't started yet (pending or accepted)
    public List<BookingRequest> MySessions
    {
        get
        {
            return Service.Requests
                .Where(r => r.StudentId == CurrentUserId && r.CanChange)
                .OrderBy(r => r.SessionDate)
                .ToList();
        }
    }

    // you can only have one request waiting for an answer per service
    public bool HasPendingRequest => MySessions.Any(r => r.Status == RequestStatus.Pending);

    public List<Review> Reviews { get; private set; } = new List<Review>();

    // the logged in student's own review (or null)
    public Review? MyReview => Reviews.FirstOrDefault(r => r.StudentId == CurrentUserId);

    // students with at least 1 completed session here can leave a review
    public bool CanReview => Service.Requests.Any(r => r.StudentId == CurrentUserId && r.Status == RequestStatus.Completed);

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
        else if (Service.Tutor.IsBanned)
            ModelState.AddModelError(string.Empty, "This tutor isn't available anymore.");
        else if (HasPendingRequest)
            ModelState.AddModelError(string.Empty, "You already have a pending request for this service.");

        // check the date and time from the calendar
        if (Booking.SessionDate != null)
        {
            string? error = await BookingRules.CheckTimeAsync(Db, Service.TutorId, CurrentUserId.Value,
                Booking.SessionDate.Value, Booking.DurationMinutes);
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

        var student = await Db.Users.FirstAsync(u => u.Id == CurrentUserId);
        Db.AddNotification(Service.TutorId,
            $"{student.Name} wants to book \"{Service.Title}\" on {Ui.SessionTime(request)}.", "/Tutoring/Mine");
        await Db.SaveChangesAsync();

        Flash($"Request sent for {Ui.SessionTime(request)}! {Service.Tutor.Name.Split(' ')[0]} will get back to you soon.");
        return RedirectToPage(new { id });
    }

    // saves a new review, or changes the old one
    public async Task<IActionResult> OnPostSaveReviewAsync(int id, int stars, string? comment)
    {
        if (CurrentUserId == null)
            return RedirectToLogin();
        if (!await LoadAsync(id))
            return NotFound();

        if (!CanReview)
        {
            Flash("You can leave a review after you complete a session with this tutor.", true);
            return RedirectToPage(new { id });
        }

        comment = comment?.Trim() ?? "";
        if (stars < 1 || stars > 5)
        {
            Flash("Pick 1 to 5 stars.", true);
            return GoToReviews(id);
        }
        if (comment.Length > 1000)
        {
            Flash("Reviews can be up to 1,000 characters.", true);
            return GoToReviews(id);
        }

        var review = await Db.Reviews.FirstOrDefaultAsync(r => r.TutorServiceId == id && r.StudentId == CurrentUserId);
        bool tellTutor = review == null || review.Stars != stars; // not when only the comment changed
        string what = "changed their rating of";
        if (review == null)
        {
            what = "rated";
            review = new Review { TutorServiceId = id, StudentId = CurrentUserId.Value };
            Db.Reviews.Add(review);
            Flash("Thanks! Your review was posted.");
        }
        else
        {
            review.EditedAt = DateTime.Now;
            Flash("Your review was updated.");
        }
        review.Stars = stars;
        review.Comment = comment;

        if (tellTutor)
        {
            var student = await Db.Users.AsNoTracking().FirstAsync(u => u.Id == CurrentUserId);
            Db.AddNotification(Service.TutorId, $"{student.Name} {what} \"{Service.Title}\": {stars} out of 5 stars.",
                $"/Tutoring/Details/{id}#reviews");
        }
        await Db.SaveChangesAsync();
        await Db.UpdateRatingAsync(id);
        return GoToReviews(id);
    }

    // students can delete their own review, moderators can delete any
    public async Task<IActionResult> OnPostDeleteReviewAsync(int id, int reviewId)
    {
        if (CurrentUserId == null)
            return RedirectToLogin();

        var review = await Db.Reviews.Include(r => r.TutorService)
            .FirstOrDefaultAsync(r => r.Id == reviewId && r.TutorServiceId == id);
        if (review == null)
            return GoToReviews(id);

        if (review.StudentId == CurrentUserId)
        {
            // reports about it stay open with a saved copy
            Db.Reviews.Remove(review);
            await Db.SaveChangesAsync();
            await Db.UpdateRatingAsync(id);
            Flash("Your review was deleted.");
        }
        else if (IsModerator)
        {
            await Db.DeleteReviewAsModeratorAsync(review);
            Flash("The review was deleted.");
        }
        else
        {
            return Forbid();
        }
        return GoToReviews(id);
    }

    private IActionResult GoToReviews(int id)
    {
        return LocalRedirect($"/Tutoring/Details/{id}#reviews");
    }

    // Deleting a service only hides it, so the old sessions stay in the history.
    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        if (CurrentUserId == null)
            return RedirectToLogin();

        var service = await Db.TutorServices.Include(s => s.Requests).FirstOrDefaultAsync(s => s.Id == id);
        if (service == null || service.IsHidden)
            return RedirectToPage("/Tutoring/Index");

        bool isOwner = service.TutorId == CurrentUserId;
        if (!isOwner && !IsModerator)
            return Forbid();

        service.IsHidden = true;

        // a moderator removing it takes care of its reports (the owner deleting it doesn't)
        if (!isOwner)
            await Db.Reports.Where(r => r.TutorServiceId == id && r.Status == ReportStatus.Open)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReportStatus.Resolved));
        await Db.ReplaceNotificationLinksAsync($"/Tutoring/Details/{id}", "/Tutoring/History");

        // the upcoming sessions can't happen anymore
        foreach (var request in service.Requests)
        {
            if (!request.CanChange)
                continue;

            if (request.Status == RequestStatus.Pending)
                request.Status = RequestStatus.Declined;
            else
                request.Status = RequestStatus.Cancelled;
            Db.AddNotification(request.StudentId,
                $"\"{service.Title}\" was deleted, so your session on {Ui.SessionTime(request)} won't happen.", "/Tutoring/History");
        }
        if (!isOwner)
            Db.AddNotification(service.TutorId, $"A moderator removed your tutoring service \"{service.Title}\".", "/Tutoring/Mine");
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
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsHidden);
        if (s == null)
            return false;

        Service = s;
        MoreFromTutor = await Db.ServiceCards().Where(x => x.TutorId == s.TutorId && x.Id != id).ToListAsync();

        Reviews = await Db.Reviews.AsNoTracking()
            .Include(r => r.Student)
            .Where(r => r.TutorServiceId == id)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        Fields.Booking = Booking;
        Fields.Rate = s.Rate;
        Fields.Availability = s.Availability;
        Fields.BusyTimesJson = await BookingRules.GetBusyTimesJsonAsync(Db, s.TutorId);

        return true;
    }
}
