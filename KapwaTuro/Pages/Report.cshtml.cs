using System.ComponentModel.DataAnnotations;
using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages;

// Page for reporting a question (/Report?questionId=5), a message (/Report?messageId=7)
// a comment (/Report?commentId=9), an answer (/Report?answerId=3), a review (/Report?reviewId=2)
// or a tutoring service (/Report?serviceId=4).
// You have to be logged in (see Program.cs).
public class ReportModel : KtPageModel
{
    public ReportModel(AppDbContext db) : base(db)
    {
    }

    [BindProperty(SupportsGet = true)] public int? QuestionId { get; set; }
    [BindProperty(SupportsGet = true)] public int? MessageId { get; set; }
    [BindProperty(SupportsGet = true)] public int? CommentId { get; set; }
    [BindProperty(SupportsGet = true)] public int? AnswerId { get; set; }
    [BindProperty(SupportsGet = true)] public int? ReviewId { get; set; }
    [BindProperty(SupportsGet = true)] public int? ServiceId { get; set; }

    [BindProperty]
    [Required(ErrorMessage = "Pick a reason.")]
    public string Reason { get; set; } = "";

    [BindProperty]
    [StringLength(500, ErrorMessage = "Keep it under 500 characters.")]
    public string? Details { get; set; }

    // the thing being reported (only one of these is set)
    public Question? ReportedQuestion { get; private set; }
    public Message? ReportedMessage { get; private set; }
    public Comment? ReportedComment { get; private set; }
    public Answer? ReportedAnswer { get; private set; }
    public Review? ReportedReview { get; private set; }
    public TutorService? ReportedService { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        string? error = await LoadAsync();
        if (error != null)
        {
            Flash(error, true);
            return GoBack();
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        string? error = await LoadAsync();
        if (error != null)
        {
            Flash(error, true);
            return GoBack();
        }

        if (!Catalog.ReportReasons.Contains(Reason))
            ModelState.AddModelError(nameof(Reason), "Pick a reason.");
        if (!ModelState.IsValid)
            return Page();

        var report = new Report
        {
            ReporterId = CurrentUserId!.Value,
            QuestionId = ReportedQuestion?.Id,
            MessageId = ReportedMessage?.Id,
            CommentId = ReportedComment?.Id,
            AnswerId = ReportedAnswer?.Id,
            ReviewId = ReportedReview?.Id,
            TutorServiceId = ReportedService?.Id,
            Reason = Reason,
            Details = Details?.Trim() ?? ""
        };

        // save a copy of the content in case it gets deleted later
        if (ReportedQuestion != null)
        {
            report.ItemType = "Question";
            report.SavedTitle = ReportedQuestion.Title;
            report.SavedText = Cut(ReportedQuestion.Body, 2000);
            report.SavedAuthor = ReportedQuestion.Author.Name;
        }
        else if (ReportedMessage != null)
        {
            report.ItemType = "Message";
            report.SavedText = ReportedMessage.Body;
            report.SavedAuthor = ReportedMessage.Sender.Name;
        }
        else if (ReportedComment != null)
        {
            report.ItemType = "Comment";
            report.SavedTitle = ReportedComment.Question.Title;
            report.SavedText = ReportedComment.Body;
            report.SavedAuthor = ReportedComment.Author.Name;
        }
        else if (ReportedAnswer != null)
        {
            report.ItemType = "Answer";
            report.SavedTitle = ReportedAnswer.Question.Title;
            report.SavedText = Cut(ReportedAnswer.Body, 2000);
            report.SavedAuthor = ReportedAnswer.Author.Name;
        }
        else if (ReportedReview != null)
        {
            report.ItemType = "Review";
            report.SavedTitle = ReportedReview.TutorService.Title;
            report.SavedText = $"{ReportedReview.Stars} out of 5 stars. {ReportedReview.Comment}";
            report.SavedAuthor = ReportedReview.Student.Name;
        }

        else if (ReportedService != null)
        {
            report.ItemType = "Service";
            report.SavedTitle = ReportedService.Title;
            report.SavedText = Cut(ReportedService.Description, 2000);
            report.SavedAuthor = ReportedService.Tutor.Name;
        }

        Db.Reports.Add(report);
        await Db.SaveChangesAsync();

        Flash("Thanks for reporting. A moderator will look at it soon.");
        return GoBack();
    }

    // Finds the question, message, comment, answer or review. Returns an error message if it can't be reported.
    private async Task<string?> LoadAsync()
    {
        int me = CurrentUserId!.Value;

        // only one thing can be reported at a time, and a service comes last
        if (QuestionId != null || MessageId != null || CommentId != null || AnswerId != null || ReviewId != null)
            ServiceId = null;

        if (QuestionId != null)
        {
            MessageId = null; // only one thing can be reported at a time
            CommentId = null;
            AnswerId = null;
            ReviewId = null;
            ReportedQuestion = await Db.Questions.AsNoTracking()
                .Include(q => q.Author)
                .FirstOrDefaultAsync(q => q.Id == QuestionId);
            if (ReportedQuestion == null)
                return "That question doesn't exist anymore.";
            if (ReportedQuestion.AuthorId == me)
                return "You can't report your own question.";
        }
        else if (MessageId != null)
        {
            CommentId = null;
            AnswerId = null;
            ReviewId = null;
            // you can only report messages that were sent to you
            // (don't load other people's messages, GoBack() would show who sent them)
            ReportedMessage = await Db.Messages.AsNoTracking()
                .Include(m => m.Sender)
                .FirstOrDefaultAsync(m => m.Id == MessageId && m.RecipientId == me);
            if (ReportedMessage == null)
                return "You can only report messages that were sent to you.";
        }
        else if (CommentId != null)
        {
            AnswerId = null;
            ReviewId = null;
            ReportedComment = await Db.Comments.AsNoTracking()
                .Include(c => c.Author)
                .Include(c => c.Question)
                .FirstOrDefaultAsync(c => c.Id == CommentId);
            if (ReportedComment == null || ReportedComment.IsDeleted)
                return "That comment doesn't exist anymore.";
            if (ReportedComment.AuthorId == me)
                return "You can't report your own comment.";
        }
        else if (AnswerId != null)
        {
            ReviewId = null;
            ReportedAnswer = await Db.Answers.AsNoTracking()
                .Include(a => a.Author)
                .Include(a => a.Question)
                .FirstOrDefaultAsync(a => a.Id == AnswerId);
            if (ReportedAnswer == null)
                return "That answer doesn't exist anymore.";
            if (ReportedAnswer.AuthorId == me)
                return "You can't report your own answer.";
        }
        else if (ReviewId != null)
        {
            ReportedReview = await Db.Reviews.AsNoTracking()
                .Include(r => r.Student)
                .Include(r => r.TutorService)
                .FirstOrDefaultAsync(r => r.Id == ReviewId && !r.TutorService.IsHidden);
            if (ReportedReview == null)
                return "That review doesn't exist anymore.";
            if (ReportedReview.StudentId == me)
                return "You can't report your own review.";
        }
        else if (ServiceId != null)
        {
            ReportedService = await Db.TutorServices.AsNoTracking()
                .Include(s => s.Tutor)
                .FirstOrDefaultAsync(s => s.Id == ServiceId && !s.IsHidden);
            if (ReportedService == null)
                return "That tutoring service doesn't exist anymore.";
            if (ReportedService.TutorId == me)
                return "You can't report your own tutoring service.";
        }
        else
        {
            return "Nothing to report.";
        }

        // don't let the same person report the same thing twice
        bool alreadyReported = await Db.Reports.AnyAsync(r =>
            r.ReporterId == me &&
            r.Status == ReportStatus.Open &&
            r.QuestionId == QuestionId &&
            r.MessageId == MessageId &&
            r.CommentId == CommentId &&
            r.AnswerId == AnswerId &&
            r.ReviewId == ReviewId &&
            r.TutorServiceId == ServiceId);
        if (alreadyReported)
            return "You already reported this. A moderator will look at it soon.";

        return null;
    }

    private static string Cut(string text, int max)
    {
        if (text.Length <= max)
            return text;
        return text.Substring(0, max);
    }

    private IActionResult GoBack()
    {
        if (ReportedQuestion != null)
            return RedirectToPage("/Questions/Details", new { id = ReportedQuestion.Id });
        if (ReportedMessage != null)
            return RedirectToPage("/Messages/Thread", new { name = ReportedMessage.Sender.Username });
        if (ReportedComment != null)
            return LocalRedirect($"/Questions/Details/{ReportedComment.QuestionId}#comment-{ReportedComment.Id}");
        if (ReportedAnswer != null)
            return LocalRedirect($"/Questions/Details/{ReportedAnswer.QuestionId}#answer-{ReportedAnswer.Id}");
        if (ReportedService != null)
            return RedirectToPage("/Tutoring/Details", new { id = ReportedService.Id });
        if (ReportedReview != null)
            return LocalRedirect($"/Tutoring/Details/{ReportedReview.TutorServiceId}#review-{ReportedReview.Id}");
        return RedirectToPage("/Index");
    }
}
