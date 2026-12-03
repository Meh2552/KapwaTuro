using KapwaTuro.Models;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Data;

// Queries that are used on more than one page
public static class ForumQueries
{
    // questions with the author and answers loaded (for the question cards)
    public static IQueryable<Question> QuestionCards(this AppDbContext db)
    {
        return db.Questions.AsNoTracking().Include(q => q.Author).Include(q => q.Answers);
    }

    // services with the tutor loaded (not the deleted ones or from banned tutors)
    public static IQueryable<TutorService> ServiceCards(this AppDbContext db)
    {
        return db.TutorServices.AsNoTracking().Include(s => s.Tutor).Where(s => !s.IsHidden && !s.Tutor.IsBanned);
    }

    // how many session requests are waiting for this tutor to answer
    public static Task<int> PendingRequestCountAsync(this AppDbContext db, int tutorId)
    {
        return db.BookingRequests.CountAsync(r => r.TutorService.TutorId == tutorId
            && r.Status == RequestStatus.Pending
            && r.SessionDate > DateTime.Now);
    }

    public static Task<Dictionary<string, int>> SubjectCountsAsync(this AppDbContext db)
    {
        return db.Questions.GroupBy(q => q.Subject)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);
    }

    public static Task<User?> FindByUsernameAsync(this AppDbContext db, string username)
    {
        return db.Users.FirstOrDefaultAsync(u => u.Username == username);
    }

    // Adds a notification for a user. Call SaveChangesAsync after this to save it.
    public static void AddNotification(this AppDbContext db, int userId, string text, string link)
    {
        if (text.Length > 300)
            text = text.Substring(0, 300);
        db.Notifications.Add(new Notification { UserId = userId, Text = text, Link = link });
    }

    // When a page is deleted, old notifications shouldn't open it anymore.
    // Also changes links with a # part, ex. /Questions/Details/5#answer-9
    public static Task ReplaceNotificationLinksAsync(this AppDbContext db, string oldLink, string newLink)
    {
        return db.Notifications
            .Where(n => n.Link == oldLink || n.Link.StartsWith(oldLink + "#"))
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.Link, newLink));
    }

    // A moderator deletes a comment: the replies stay, its reports are closed and the author is told.
    // The comment has to be loaded with its Question.
    public static async Task DeleteCommentAsModeratorAsync(this AppDbContext db, Comment comment)
    {
        comment.IsDeleted = true;
        comment.DeletedByModerator = true;
        comment.Body = "";
        db.AddNotification(comment.AuthorId, $"A moderator deleted your comment on \"{comment.Question.Title}\".",
            $"/Questions/Details/{comment.QuestionId}");

        var reports = await db.Reports
            .Where(r => r.CommentId == comment.Id && r.Status == ReportStatus.Open)
            .ToListAsync();
        foreach (var report in reports)
            report.Status = ReportStatus.Resolved;

        await db.SaveChangesAsync();
    }

    // Comments that are about to be really deleted (with their question or answer) can't have reports
    // pointing to them. The reports stay in the Closed tab with their saved copy.
    public static Task CloseCommentReportsAsync(this AppDbContext db, IQueryable<Comment> comments)
    {
        return db.Reports
            .Where(r => comments.Any(c => c.Id == r.CommentId))
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Status, r => r.Status == ReportStatus.Open ? ReportStatus.Resolved : r.Status)
                .SetProperty(r => r.CommentId, (int?)null));
    }

    // Same thing for answers that are about to be deleted
    public static Task CloseAnswerReportsAsync(this AppDbContext db, IQueryable<Answer> answers)
    {
        return db.Reports
            .Where(r => answers.Any(a => a.Id == r.AnswerId))
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Status, r => r.Status == ReportStatus.Open ? ReportStatus.Resolved : r.Status)
                .SetProperty(r => r.AnswerId, (int?)null));
    }

    // Works out the average stars of a service again. Call this after a review was saved or deleted.
    public static async Task UpdateRatingAsync(this AppDbContext db, int serviceId)
    {
        var stars = await db.Reviews.Where(r => r.TutorServiceId == serviceId).Select(r => r.Stars).ToListAsync();
        int count = stars.Count;
        double average = 0;
        if (count > 0)
            average = stars.Average();

        await db.TutorServices.Where(s => s.Id == serviceId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Rating, average)
                .SetProperty(x => x.ReviewCount, count));
    }

    // A moderator deletes a review: its reports are closed (with their saved copy) and the student is told.
    // The review has to be loaded with its TutorService.
    public static async Task DeleteReviewAsModeratorAsync(this AppDbContext db, Review review)
    {
        db.AddNotification(review.StudentId, $"A moderator deleted your review of \"{review.TutorService.Title}\".", "/Tutoring/History");
        await db.Reports.Where(r => r.ReviewId == review.Id && r.Status == ReportStatus.Open)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReportStatus.Resolved));
        db.Reviews.Remove(review);
        await db.SaveChangesAsync();
        await db.UpdateRatingAsync(review.TutorServiceId);
    }

    // Adds points to a user (use a negative number to remove). Points can't go below 0.
    public static Task AddPointsAsync(this AppDbContext db, int userId, int amount)
    {
        return db.Users.Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Points,
                u => u.Points + amount < 0 ? 0 : u.Points + amount));
    }
}
