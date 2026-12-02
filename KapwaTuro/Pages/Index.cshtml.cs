using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages;

public class IndexModel : KtPageModel
{
    public IndexModel(AppDbContext db) : base(db)
    {
    }

    // how many questions to show on each page
    public const int QuestionsPerPage = 5;

    // which page of questions we are on (from the url, ex. /?pageNumber=2)
    [BindProperty(SupportsGet = true)]
    public int PageNumber { get; set; } = 1;
    public int TotalPages { get; private set; }

    public List<Question> RecentQuestions { get; private set; } = new List<Question>();
    public List<TutorService> FeaturedServices { get; private set; } = new List<TutorService>();
    public List<User> Leaders { get; private set; } = new List<User>();
    public Dictionary<string, int> SubjectCounts { get; private set; } = new Dictionary<string, int>();
    public (int Questions, int Answers, int Services, int Members) Stats { get; private set; }

    public async Task OnGetAsync()
    {
        int questionCount = await Db.Questions.CountAsync();

        // work out how many pages there are (always at least 1)
        TotalPages = (int)Math.Ceiling(questionCount / (double)QuestionsPerPage);
        if (TotalPages < 1)
            TotalPages = 1;

        // keep the page number between 1 and the last page
        if (PageNumber < 1)
            PageNumber = 1;
        if (PageNumber > TotalPages)
            PageNumber = TotalPages;

        RecentQuestions = await Db.QuestionCards()
            .OrderByDescending(q => q.CreatedAt)
            .Skip((PageNumber - 1) * QuestionsPerPage)
            .Take(QuestionsPerPage)
            .ToListAsync();

        FeaturedServices = await Db.ServiceCards().OrderByDescending(s => s.Rating).Take(3).ToListAsync();
        Leaders = await Db.Users.AsNoTracking().Where(u => !u.IsBanned).OrderByDescending(u => u.Points).Take(5).ToListAsync();
        SubjectCounts = await Db.SubjectCountsAsync();
        Stats = (questionCount, await Db.Answers.CountAsync(),
                 await Db.TutorServices.CountAsync(s => !s.IsHidden && !s.Tutor.IsBanned), await Db.Users.CountAsync());
    }
}
