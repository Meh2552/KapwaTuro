using System.ComponentModel.DataAnnotations;
using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages.Tutoring;

// Requires sign-in (see AuthorizePage in Program.cs).
// The same page edits a service: /Tutoring/Create/5
public class CreateModel(AppDbContext db) : KtPageModel(db)
{
    [BindProperty] public ServiceInput Input { get; set; } = new();

    // the service being edited (null when making a new one)
    [BindProperty(SupportsGet = true)] public int? Id { get; set; }
    public bool Editing => Id != null;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!Editing)
            return Page();

        var service = await Db.TutorServices.AsNoTracking().FirstOrDefaultAsync(s => s.Id == Id && !s.IsHidden);
        if (service == null)
            return NotFound();
        if (service.TutorId != CurrentUserId)
            return Forbid();

        Input.Title = service.Title;
        Input.Subject = service.Subject;
        Input.Description = service.Description;
        Input.IsFree = service.Rate == 0;
        Input.Rate = service.Rate == 0 ? 150 : service.Rate;
        Input.Mode = service.Mode;
        Input.Availability = service.Availability;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        // when editing, first make sure it's your service
        TutorService? old = null;
        if (Editing)
        {
            old = await Db.TutorServices.FirstOrDefaultAsync(s => s.Id == Id && !s.IsHidden);
            if (old == null)
                return NotFound();
            if (old.TutorId != CurrentUserId)
                return Forbid();
        }

        if (!Catalog.TutoringModes.Contains(Input.Mode))
            ModelState.AddModelError("Input.Mode", "Pick a valid mode.");
        if (!Catalog.Subjects.Contains(Input.Subject))
            ModelState.AddModelError("Input.Subject", "Pick a subject.");
        if (!ModelState.IsValid) return Page();

        if (old != null)
        {
            old.Title = Input.Title.Trim();
            old.Description = Input.Description.Trim();
            old.Subject = Input.Subject;
            old.Rate = Input.IsFree ? 0 : Input.Rate;
            old.Mode = Input.Mode;
            old.Availability = Input.Availability.Trim();
            await Db.SaveChangesAsync();

            Flash("Your tutoring service was updated.");
            return RedirectToPage("/Tutoring/Details", new { id = old.Id });
        }

        var service = new TutorService
        {
            Title = Input.Title.Trim(),
            Description = Input.Description.Trim(),
            Subject = Input.Subject,
            Rate = Input.IsFree ? 0 : Input.Rate,
            Mode = Input.Mode,
            Availability = Input.Availability.Trim(),
            TutorId = CurrentUserId!.Value
        };
        Db.TutorServices.Add(service);
        await Db.SaveChangesAsync();

        Flash("Your tutoring service is live! Students can now send you booking requests.");
        return RedirectToPage("/Tutoring/Details", new { id = service.Id });
    }

    public class ServiceInput
    {
        [Required(ErrorMessage = "Give your service a title.")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "The title should be 8–100 characters.")]
        public string Title { get; set; } = "";

        [Required(ErrorMessage = "Pick a subject.")]
        public string Subject { get; set; } = "";

        [Required(ErrorMessage = "Describe what you'll teach.")]
        [StringLength(3000, MinimumLength = 40, ErrorMessage = "Write at least 40 characters so students know what to expect.")]
        public string Description { get; set; } = "";

        [Display(Name = "Offer this for free")]
        public bool IsFree { get; set; }

        [Range(0.0, 5000.0, ErrorMessage = "Rate must be between ₱0 and ₱5,000.")]
        [Display(Name = "Hourly rate (₱)")]
        public decimal Rate { get; set; } = 150;

        [Required]
        public string Mode { get; set; } = "Online";

        [Required(ErrorMessage = "When are you available?")]
        [StringLength(100)]
        public string Availability { get; set; } = "";
    }
}
