using System.ComponentModel.DataAnnotations;
using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages.Questions;

public class DetailsModel(AppDbContext db) : KtPageModel(db)
{
    public Question Question { get; private set; } = default!;
    public CommentContext Comments { get; private set; } = default!;
    public List<Question> Related { get; private set; } = [];

    public IEnumerable<Answer> SortedAnswers =>
        Question.Answers.OrderByDescending(a => a.IsBest).ThenByDescending(a => a.Votes.Count).ThenBy(a => a.CreatedAt);

    public bool IsAsker => CurrentUserId != null && CurrentUserId == Question.AuthorId;
    public bool HasAnswered => CurrentUserId != null && Question.Answers.Any(a => a.AuthorId == CurrentUserId);

    [BindProperty]
    [Required(ErrorMessage = "Write your answer first.")]
    [StringLength(5000, MinimumLength = 20, ErrorMessage = "Answers need at least 20 characters. Explain your steps!")]
    public string NewAnswer { get; set; } = "";

    public async Task<IActionResult> OnGetAsync(int id)
    {
        await Db.Questions.Where(q => q.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(q => q.Views, q => q.Views + 1));
        return await LoadAsync(id) ? Page() : NotFound();
    }

    // ───────── Answers ─────────

    public async Task<IActionResult> OnPostAnswerAsync(int id)
    {
        if (CurrentUserId is null) return RedirectToLogin();
        if (!await LoadAsync(id)) return NotFound();

        if (IsAsker) ModelState.AddModelError(nameof(NewAnswer), "You can't answer your own question.");
        else if (HasAnswered) ModelState.AddModelError(nameof(NewAnswer), "You've already answered this question.");
        if (!ModelState.IsValid) return Page();

        var answer = new Answer { QuestionId = id, AuthorId = CurrentUserId.Value, Body = NewAnswer.Trim() };
        Db.Answers.Add(answer);
        await Db.SaveChangesAsync();
        await Db.AddPointsAsync(CurrentUserId.Value, PointRules.AnswerReward);

        // tell the asker (unless they muted this question)
        if (!Question.IsMuted)
        {
            var answerer = await Db.Users.AsNoTracking().FirstAsync(u => u.Id == CurrentUserId);
            Db.AddNotification(Question.AuthorId, $"{answerer.Name} answered your question \"{Question.Title}\".",
                $"/Questions/Details/{id}#answer-{answer.Id}");
            await Db.SaveChangesAsync();
        }

        Flash($"Answer posted! You earned +{PointRules.AnswerReward} points.");
        return RedirectToAnchor(id, $"answer-{answer.Id}");
    }

    public async Task<IActionResult> OnPostVoteAsync(int id, int answerId)
    {
        if (CurrentUserId is null) return RedirectToLogin();
        var answer = await Db.Answers.FirstOrDefaultAsync(a => a.Id == answerId && a.QuestionId == id);

        string? error = null;
        if (answer is null) error = "That answer no longer exists.";
        else if (answer.AuthorId == CurrentUserId) error = "You can't mark your own answer as helpful.";
        else if (await Db.AnswerVotes.AnyAsync(v => v.AnswerId == answerId && v.UserId == CurrentUserId))
            error = "You already marked this answer as helpful.";

        if (error is null)
        {
            Db.AnswerVotes.Add(new AnswerVote { AnswerId = answerId, UserId = CurrentUserId.Value });
            await Db.SaveChangesAsync();
            await Db.AddPointsAsync(answer!.AuthorId, PointRules.HelpfulVoteReward);
        }

        Flash(error ?? "Thanks! You marked this answer as helpful.", error != null);
        return RedirectToAnchor(id, $"answer-{answerId}");
    }

    public async Task<IActionResult> OnPostBestAsync(int id, int answerId)
    {
        if (CurrentUserId is null) return RedirectToLogin();
        var q = await Db.Questions.Include(x => x.Answers).FirstOrDefaultAsync(x => x.Id == id);
        var answer = q?.Answers.FirstOrDefault(a => a.Id == answerId);

        string? error = null;
        if (q is null || answer is null) error = "That answer no longer exists.";
        else if (q.AuthorId != CurrentUserId) error = "Only the person who asked can choose the best answer.";
        else if (q.IsSolved) error = "A best answer was already chosen.";

        if (error is null)
        {
            answer!.IsBest = true;
            Db.AddNotification(answer.AuthorId,
                $"Your answer to \"{q!.Title}\" was chosen as the best answer! You earned +{PointRules.BestAnswerReward} points.",
                $"/Questions/Details/{id}#answer-{answerId}");
            await Db.SaveChangesAsync();
            await Db.AddPointsAsync(answer.AuthorId, PointRules.BestAnswerReward);
        }

        Flash(error ?? $"Best answer chosen! The answerer earned +{PointRules.BestAnswerReward} points.", error != null);
        return RedirectToAnchor(id, $"answer-{answerId}");
    }

    // the asker can turn off (or on) the notifications about new answers
    public async Task<IActionResult> OnPostToggleMuteAsync(int id)
    {
        if (CurrentUserId is null) return RedirectToLogin();
        var question = await Db.Questions.FirstOrDefaultAsync(q => q.Id == id);
        if (question is null) return NotFound();
        if (question.AuthorId != CurrentUserId) return Forbid();

        question.IsMuted = !question.IsMuted;
        await Db.SaveChangesAsync();

        if (question.IsMuted)
            Flash("Muted. You won't get notifications about new answers to this question.");
        else
            Flash("Unmuted. You'll get notifications about new answers again.");
        return RedirectToPage(new { id });
    }

    // ───────── Comments (nested) ─────────

    public async Task<IActionResult> OnPostCommentAsync(int id, int? answerId, int? parentId, string? body)
    {
        if (CurrentUserId is null) return RedirectToLogin();

        body = body?.Trim();
        if (string.IsNullOrEmpty(body) || body.Length < 2 || body.Length > 1000)
        {
            Flash("Comments must be between 2 and 1,000 characters.", isError: true);
            return RedirectToPage(new { id });
        }
        if (!await Db.Questions.AnyAsync(q => q.Id == id)) return NotFound();

        if (parentId is int pid)
        {
            var parent = await Db.Comments.FirstOrDefaultAsync(c => c.Id == pid && c.QuestionId == id);
            if (parent is null || parent.IsDeleted)
            {
                Flash("That comment can't be replied to anymore.", isError: true);
                return RedirectToPage(new { id });
            }
            answerId = parent.AnswerId; // a reply lives in the same thread as its parent
        }
        else if (answerId is int aid && !await Db.Answers.AnyAsync(a => a.Id == aid && a.QuestionId == id))
        {
            return NotFound();
        }

        var comment = new Comment
        {
            QuestionId = id, AnswerId = answerId, ParentId = parentId,
            AuthorId = CurrentUserId.Value, Body = body
        };
        Db.Comments.Add(comment);
        await Db.SaveChangesAsync();

        return RedirectToAnchor(id, $"comment-{comment.Id}");
    }

    public async Task<IActionResult> OnPostDeleteCommentAsync(int id, int commentId)
    {
        if (CurrentUserId is null) return RedirectToLogin();
        var comment = await Db.Comments.Include(c => c.Question).FirstOrDefaultAsync(c => c.Id == commentId && c.QuestionId == id);
        if (comment is null || comment.IsDeleted) return RedirectToPage(new { id });

        var isOwn = comment.AuthorId == CurrentUserId;
        if (!isOwn && !IsModerator) return Forbid();

        if (isOwn)
        {
            // Soft delete: replies underneath stay readable.
            // Reports about it stay open, so you can't hide from a report by deleting your comment.
            comment.IsDeleted = true;
            comment.Body = "";
            await Db.SaveChangesAsync();
        }
        else
        {
            await Db.DeleteCommentAsModeratorAsync(comment);
        }

        Flash(isOwn ? "Your comment was deleted." : "Comment removed.");
        return RedirectToAnchor(id, $"comment-{commentId}");
    }

    // ───────── Moderation ─────────

    public async Task<IActionResult> OnPostDeleteAnswerAsync(int id, int answerId)
    {
        if (!IsModerator) return Forbid();
        var answer = await Db.Answers.Include(a => a.Votes).Include(a => a.Question).FirstOrDefaultAsync(a => a.Id == answerId && a.QuestionId == id);
        if (answer is null) return RedirectToPage(new { id });

        // Take back the points this answer earned.
        int earned = PointsEarned(answer);

        await using var tx = await Db.Database.BeginTransactionAsync();
        await Db.CloseAnswerReportsAsync(Db.Answers.Where(a => a.Id == answerId));
        await Db.CloseCommentReportsAsync(Db.Comments.Where(c => c.AnswerId == answerId));
        await Db.Comments.Where(c => c.AnswerId == answerId).ExecuteDeleteAsync();
        Db.Answers.Remove(answer); // votes are removed by cascade
        if (answer.AuthorId != CurrentUserId)
            Db.AddNotification(answer.AuthorId,
                $"A moderator deleted your answer to \"{answer.Question.Title}\". The points it earned were taken back.",
                $"/Questions/Details/{id}");
        await Db.SaveChangesAsync();
        await Db.AddPointsAsync(answer.AuthorId, -earned);
        await tx.CommitAsync();

        Flash("Answer deleted by moderator.");
        return RedirectToPage(new { id });
    }

    // The asker can delete their own question, but only while it has no answers
    // (deleting answers would take away other students' points).
    public async Task<IActionResult> OnPostDeleteMineAsync(int id)
    {
        if (CurrentUserId is null) return RedirectToLogin();
        var question = await Db.Questions.Include(q => q.Answers).FirstOrDefaultAsync(q => q.Id == id);
        if (question is null) return RedirectToPage("/Questions/Index");
        if (question.AuthorId != CurrentUserId) return Forbid();
        if (question.Answers.Count > 0)
        {
            Flash("Someone already answered this question, so it can't be deleted anymore.", isError: true);
            return RedirectToPage(new { id });
        }

        await using var tx = await Db.Database.BeginTransactionAsync();
        // reports about it stay open with a saved copy, so you can't hide from a report by deleting
        await Db.CloseCommentReportsAsync(Db.Comments.Where(c => c.QuestionId == id));
        await Db.Comments.Where(c => c.QuestionId == id).ExecuteDeleteAsync();
        await Db.ReplaceNotificationLinksAsync($"/Questions/Details/{id}", "/Questions");
        Db.Questions.Remove(question);
        await Db.SaveChangesAsync();
        await tx.CommitAsync();

        Flash("Your question was deleted.");
        return RedirectToPage("/Questions/Index");
    }

    public async Task<IActionResult> OnPostDeleteQuestionAsync(int id)
    {
        if (!IsModerator) return Forbid();
        var question = await Db.Questions
            .Include(q => q.Answers).ThenInclude(a => a.Votes)
            .FirstOrDefaultAsync(q => q.Id == id);
        if (question is null) return RedirectToPage("/Questions/Index");

        // remember what to take back before the answers are deleted
        var answers = question.Answers.ToList();

        await using var tx = await Db.Database.BeginTransactionAsync();
        // deleting the question takes care of its open reports, so close them
        // (the reports stay in the Closed tab with a saved copy of the question)
        await Db.Reports.Where(r => r.QuestionId == id && r.Status == ReportStatus.Open)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReportStatus.Resolved));
        await Db.CloseAnswerReportsAsync(Db.Answers.Where(a => a.QuestionId == id));
        await Db.CloseCommentReportsAsync(Db.Comments.Where(c => c.QuestionId == id));
        await Db.Comments.Where(c => c.QuestionId == id).ExecuteDeleteAsync();
        // take back the points the answers earned (same as deleting an answer)
        foreach (var answer in answers)
            await Db.AddPointsAsync(answer.AuthorId, -PointsEarned(answer));

        // tell the asker and everyone who answered (but not the moderator who is deleting it)
        if (question.AuthorId != CurrentUserId)
            Db.AddNotification(question.AuthorId, $"A moderator deleted your question \"{question.Title}\".", "/Questions");
        foreach (var answer in answers)
        {
            if (answer.AuthorId != CurrentUserId)
                Db.AddNotification(answer.AuthorId,
                    $"A moderator deleted the question \"{question.Title}\" that you answered. The points your answer earned were taken back.",
                    "/Questions");
        }

        await Db.ReplaceNotificationLinksAsync($"/Questions/Details/{id}", "/Questions");
        Db.Questions.Remove(question); // answers and their votes are removed by cascade
        await Db.SaveChangesAsync();
        await tx.CommitAsync();

        Flash($"Question \"{question.Title}\" was deleted.");
        return RedirectToPage("/Questions/Index");
    }

    // ───────── Helpers ─────────

    // all the points an answer gave its author
    private static int PointsEarned(Answer answer)
    {
        int points = PointRules.AnswerReward + answer.Votes.Count * PointRules.HelpfulVoteReward;
        if (answer.IsBest)
            points += PointRules.BestAnswerReward;
        return points;
    }

    private IActionResult RedirectToAnchor(int id, string anchor) =>
        Redirect($"{Url.Page("/Questions/Details", new { id })}#{anchor}");

    private async Task<bool> LoadAsync(int id)
    {
        var q = await Db.Questions.AsNoTracking()
            .Include(x => x.Author)
            .Include(x => x.Answers).ThenInclude(a => a.Author)
            .Include(x => x.Answers).ThenInclude(a => a.Votes)
            .Include(x => x.Comments).ThenInclude(c => c.Author)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id);
        if (q is null) return false;

        Question = q;
        Comments = new CommentContext(q.Id, q.Comments, CurrentUserId, IsModerator);
        Related = await Db.Questions.AsNoTracking().Include(x => x.Answers)
            .Where(x => x.Subject == q.Subject && x.Id != id)
            .OrderByDescending(x => x.CreatedAt).Take(5).ToListAsync();
        return true;
    }
}
