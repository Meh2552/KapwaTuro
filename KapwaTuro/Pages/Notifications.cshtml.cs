using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages;

// The page behind the bell in the navbar. You have to be logged in (see Program.cs).
public class NotificationsModel : KtPageModel
{
    public NotificationsModel(AppDbContext db) : base(db)
    {
    }

    public List<Notification> Items { get; private set; } = new List<Notification>();

    public async Task OnGetAsync()
    {
        int me = CurrentUserId!.Value;

        // the latest 50, loaded before marking them as read so the page can still show which are new
        Items = await Db.Notifications.AsNoTracking()
            .Where(n => n.UserId == me)
            .OrderByDescending(n => n.Id)
            .Take(50)
            .ToListAsync();

        // opening the page marks everything as read
        await Db.Notifications
            .Where(n => n.UserId == me && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));
    }
}
