using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages.Tutoring;

public class IndexModel(AppDbContext db) : KtPageModel(db)
{
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string? Subject { get; set; }
    [BindProperty(SupportsGet = true)] public string? Mode { get; set; }
    [BindProperty(SupportsGet = true)] public string? Price { get; set; }
    [BindProperty(SupportsGet = true)] public int? MinRating { get; set; }   // ex. 4 = 4 stars and up
    [BindProperty(SupportsGet = true)] public string? Sort { get; set; }     // empty = top rated

    public List<TutorService> Services { get; private set; } = [];
    public int PendingCount { get; private set; }   // requests waiting for my answer

    public bool HasFilters => !string.IsNullOrWhiteSpace(Search) || !string.IsNullOrEmpty(Subject)
                              || !string.IsNullOrEmpty(Mode) || !string.IsNullOrEmpty(Price)
                              || MinRating != null || !string.IsNullOrEmpty(Sort);

    public async Task OnGetAsync()
    {
        var query = Db.ServiceCards();
        if (!string.IsNullOrWhiteSpace(Search))
        {
            var s = Search.Trim();
            query = query.Where(x => x.Title.Contains(s) || x.Description.Contains(s) || x.Tutor.Name.Contains(s));
        }
        if (!string.IsNullOrEmpty(Subject)) query = query.Where(x => x.Subject == Subject);
        if (!string.IsNullOrEmpty(Mode)) query = query.Where(x => x.Mode == Mode);
        query = Price switch
        {
            "free" => query.Where(x => x.Rate == 0),
            "paid" => query.Where(x => x.Rate > 0),
            _ => query
        };

        // only services that really have reviews count for "4 stars and up"
        if (MinRating != null)
            query = query.Where(x => x.ReviewCount > 0 && x.Rating >= MinRating.Value);

        if (Sort == "sessions")
            query = query.OrderByDescending(x => x.SessionsDone).ThenByDescending(x => x.Rating);
        else if (Sort == "newest")
            query = query.OrderByDescending(x => x.CreatedAt);
        else if (Sort == "cheapest")
            query = query.OrderBy(x => x.Rate).ThenByDescending(x => x.Rating);
        else
            query = query.OrderByDescending(x => x.Rating).ThenByDescending(x => x.ReviewCount).ThenByDescending(x => x.CreatedAt);

        Services = await query.ToListAsync();

        if (CurrentUserId != null)
            PendingCount = await Db.PendingRequestCountAsync(CurrentUserId.Value);
    }
}
