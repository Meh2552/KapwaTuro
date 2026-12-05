using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages.Moderation;

// List of reports for moderators and admins.
public class ReportsModel : KtPageModel
{
    public ReportsModel(AppDbContext db) : base(db)
    {
    }

    // "open" (default) or "closed"
    [BindProperty(SupportsGet = true)] public string? Show { get; set; }

    public bool ShowingClosed => Show == "closed";
    public List<Report> Reports { get; private set; } = new List<Report>();
    public int OpenCount { get; private set; }

    // for message reports: the conversation around the reported message (key = report id)
    public Dictionary<int, List<Message>> History { get; private set; } = new Dictionary<int, List<Message>>();

    public async Task<IActionResult> OnGetAsync()
    {
        if (!IsModerator)
            return Forbid();

        var query = Db.Reports.AsNoTracking()
            .Include(r => r.Reporter)
            .Include(r => r.Question).ThenInclude(q => q!.Author)
            .Include(r => r.Message).ThenInclude(m => m!.Sender)
            .Include(r => r.Message).ThenInclude(m => m!.Recipient)
            .Include(r => r.TutorService).ThenInclude(x => x!.Tutor)
            .Include(r => r.Review).ThenInclude(x => x!.Student)
            .Include(r => r.Review).ThenInclude(x => x!.TutorService)
            .Include(r => r.Answer).ThenInclude(a => a!.Author)
            .Include(r => r.Answer).ThenInclude(a => a!.Question)
            .Include(r => r.Comment).ThenInclude(c => c!.Author)
            .Include(r => r.Comment).ThenInclude(c => c!.Question)
            .AsSplitQuery();

        if (ShowingClosed)
            query = query.Where(r => r.Status != ReportStatus.Open).OrderByDescending(r => r.CreatedAt);
        else
            query = query.Where(r => r.Status == ReportStatus.Open).OrderBy(r => r.CreatedAt); // oldest first

        Reports = await query.Take(100).ToListAsync();
        OpenCount = await Db.Reports.CountAsync(r => r.Status == ReportStatus.Open);

        // load the message history for each reported message
        foreach (var report in Reports)
        {
            if (report.Message == null)
                continue;

            var m = report.Message;
            var history = await Db.Messages.AsNoTracking()
                .Where(x => ((x.SenderId == m.SenderId && x.RecipientId == m.RecipientId) ||
                             (x.SenderId == m.RecipientId && x.RecipientId == m.SenderId))
                            && x.SentAt <= m.SentAt)
                .OrderByDescending(x => x.SentAt)
                .Take(10)
                .ToListAsync();
            history.Reverse(); // oldest first
            History[report.Id] = history;
        }

        return Page();
    }

    public async Task<IActionResult> OnPostResolveAsync(int id)
    {
        return await SetStatusAsync(id, ReportStatus.Resolved, "Report marked as resolved.");
    }

    public async Task<IActionResult> OnPostDismissAsync(int id)
    {
        return await SetStatusAsync(id, ReportStatus.Dismissed, "Report dismissed.");
    }

    public async Task<IActionResult> OnPostReopenAsync(int id)
    {
        return await SetStatusAsync(id, ReportStatus.Open, "Report opened again.");
    }

    private async Task<IActionResult> SetStatusAsync(int id, ReportStatus status, string message)
    {
        if (!IsModerator)
            return Forbid();

        var report = await Db.Reports.FirstOrDefaultAsync(r => r.Id == id);
        if (report == null)
        {
            Flash("That report doesn't exist anymore.", true);
            return RedirectToPage(new { Show });
        }

        report.Status = status;
        await Db.SaveChangesAsync();
        Flash(message);
        return RedirectToPage(new { Show });
    }

    // deletes a reported message. The report stays (in the Closed tab) with a saved copy of the message.
    public async Task<IActionResult> OnPostDeleteMessageAsync(int id)
    {
        if (!IsModerator)
            return Forbid();

        var report = await Db.Reports.Include(r => r.Message).FirstOrDefaultAsync(r => r.Id == id);
        if (report == null || report.Message == null)
        {
            Flash("That message doesn't exist anymore.", true);
            return RedirectToPage(new { Show });
        }

        int messageId = report.Message.Id;

        // close every open report about this message
        await Db.Reports.Where(r => r.MessageId == messageId && r.Status == ReportStatus.Open)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReportStatus.Resolved));

        Db.Messages.Remove(report.Message); // the reports' MessageId becomes null
        await Db.SaveChangesAsync();
        Flash("The message was deleted. The report was moved to the Closed tab.");
        return RedirectToPage(new { Show });
    }

    // deletes a reported comment. The replies under it stay, and so does the report (in the Closed tab).
    public async Task<IActionResult> OnPostDeleteCommentAsync(int id)
    {
        if (!IsModerator)
            return Forbid();

        var report = await Db.Reports
            .Include(r => r.Comment).ThenInclude(c => c!.Question)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (report == null || report.Comment == null || report.Comment.IsDeleted)
        {
            Flash("That comment doesn't exist anymore.", true);
            return RedirectToPage(new { Show });
        }

        await Db.DeleteCommentAsModeratorAsync(report.Comment);
        Flash("The comment was deleted. The report was moved to the Closed tab.");
        return RedirectToPage(new { Show });
    }

    // deletes a reported review. The report stays (in the Closed tab) with a saved copy.
    public async Task<IActionResult> OnPostDeleteReviewAsync(int id)
    {
        if (!IsModerator)
            return Forbid();

        var report = await Db.Reports
            .Include(r => r.Review).ThenInclude(x => x!.TutorService)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (report == null || report.Review == null)
        {
            Flash("That review doesn't exist anymore.", true);
            return RedirectToPage(new { Show });
        }

        await Db.DeleteReviewAsModeratorAsync(report.Review);
        Flash("The review was deleted. The report was moved to the Closed tab.");
        return RedirectToPage(new { Show });
    }
}
