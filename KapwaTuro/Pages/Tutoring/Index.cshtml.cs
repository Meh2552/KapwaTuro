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

    public List<TutorService> Services { get; private set; } = [];
    public int PendingCount { get; private set; }   // requests waiting for my answer

    public bool HasFilters => !string.IsNullOrWhiteSpace(Search) || !string.IsNullOrEmpty(Subject)
                              || !string.IsNullOrEmpty(Mode) || !string.IsNullOrEmpty(Price);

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

        Services = await query.OrderByDescending(x => x.Rating).ThenByDescending(x => x.CreatedAt).ToListAsync();

        if (CurrentUserId != null)
            PendingCount = await Db.PendingRequestCountAsync(CurrentUserId.Value);
    }
}
