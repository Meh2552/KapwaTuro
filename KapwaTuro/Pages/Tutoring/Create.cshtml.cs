using System.ComponentModel.DataAnnotations;
using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Mvc;

namespace KapwaTuro.Pages.Tutoring;

// Requires sign-in (see AuthorizePage in Program.cs).
public class CreateModel(AppDbContext db) : KtPageModel(db)
{
    [BindProperty] public ServiceInput Input { get; set; } = new();

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!Catalog.TutoringModes.Contains(Input.Mode))
            ModelState.AddModelError("Input.Mode", "Pick a valid mode.");
        if (!Catalog.Subjects.Contains(Input.Subject))
            ModelState.AddModelError("Input.Subject", "Pick a subject.");
        if (!ModelState.IsValid) return Page();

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
