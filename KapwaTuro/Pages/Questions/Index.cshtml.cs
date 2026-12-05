using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages.Questions;

public class IndexModel : KtPageModel
{
    public IndexModel(AppDbContext db) : base(db)
    {
    }

    public const int QuestionsPerPage = 10;

    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string? Subject { get; set; }
    [BindProperty(SupportsGet = true)] public string? Filter { get; set; }
    [BindProperty(SupportsGet = true)] public int PageNumber { get; set; } = 1;
    [BindProperty(SupportsGet = true)] public string? Sort { get; set; }   // "views" = most viewed, empty = newest

    public List<Question> Questions { get; private set; } = new List<Question>();
    public Dictionary<string, int> SubjectCounts { get; private set; } = new Dictionary<string, int>();
    public int TotalCount { get; private set; }     // all questions
    public int MatchCount { get; private set; }     // questions that match the search/filter
    public int TotalPages { get; private set; }

    public async Task OnGetAsync()
    {
        var query = Db.QuestionCards();

        if (!string.IsNullOrWhiteSpace(Search))
        {
            string s = Search.Trim();
            query = query.Where(q => q.Title.Contains(s) || q.Body.Contains(s));
        }

        if (!string.IsNullOrWhiteSpace(Subject))
            query = query.Where(q => q.Subject == Subject);

        if (Filter == "unanswered")
            query = query.Where(q => !q.Answers.Any());
        else if (Filter == "solved")
            query = query.Where(q => q.Answers.Any(a => a.IsBest));

        // pages
        MatchCount = await query.CountAsync();
        TotalPages = (int)Math.Ceiling(MatchCount / (double)QuestionsPerPage);
        if (TotalPages < 1)
            TotalPages = 1;
        if (PageNumber < 1)
            PageNumber = 1;
        if (PageNumber > TotalPages)
            PageNumber = TotalPages;

        if (Sort == "views")
            query = query.OrderByDescending(q => q.Views).ThenByDescending(q => q.CreatedAt);
        else
            query = query.OrderByDescending(q => q.CreatedAt);

        Questions = await query
            .Skip((PageNumber - 1) * QuestionsPerPage)
            .Take(QuestionsPerPage)
            .ToListAsync();

        SubjectCounts = await Db.SubjectCountsAsync();
        TotalCount = SubjectCounts.Values.Sum();
    }
}
