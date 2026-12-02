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

    public static IQueryable<TutorService> ServiceCards(this AppDbContext db)
    {
        return db.TutorServices.AsNoTracking().Include(s => s.Tutor);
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

    // Adds points to a user (use a negative number to remove). Points can't go below 0.
    public static Task AddPointsAsync(this AppDbContext db, int userId, int amount)
    {
        return db.Users.Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Points,
                u => u.Points + amount < 0 ? 0 : u.Points + amount));
    }
}
