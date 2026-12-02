using System.ComponentModel.DataAnnotations;
using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Mvc;

namespace KapwaTuro.Pages.Questions;

// Requires sign-in (see AuthorizePage in Program.cs). Asking is free: no points needed.
public class AskModel(AppDbContext db) : KtPageModel(db)
{
    [BindProperty] public AskInput Input { get; set; } = new();

    public void OnGet(string? subject) => Input.Subject = subject ?? "";

    public async Task<IActionResult> OnPostAsync()
    {
        if (!Catalog.Subjects.Contains(Input.Subject))
            ModelState.AddModelError("Input.Subject", "Pick a subject.");
        if (!Catalog.GradeLevels.Contains(Input.GradeLevel))
            ModelState.AddModelError("Input.GradeLevel", "Pick your grade level.");
        if (!ModelState.IsValid) return Page();

        var question = new Question
        {
            Title = Input.Title.Trim(),
            Body = Input.Body.Trim(),
            Subject = Input.Subject,
            GradeLevel = Input.GradeLevel,
            AuthorId = CurrentUserId!.Value
        };
        Db.Questions.Add(question);
        await Db.SaveChangesAsync();

        Flash("Your question is live! Fellow students can now answer it.");
        return RedirectToPage("/Questions/Details", new { id = question.Id });
    }

    public class AskInput
    {
        [Required(ErrorMessage = "Give your question a title.")]
        [StringLength(150, MinimumLength = 10, ErrorMessage = "The title should be 10–150 characters.")]
        public string Title { get; set; } = "";

        [Required(ErrorMessage = "Pick a subject.")]
        public string Subject { get; set; } = "";

        [Required(ErrorMessage = "Pick your grade level.")]
        [Display(Name = "Grade level")]
        public string GradeLevel { get; set; } = "";

        [Required(ErrorMessage = "Describe your question.")]
        [StringLength(5000, MinimumLength = 20, ErrorMessage = "Add more details (at least 20 characters).")]
        [Display(Name = "Details")]
        public string Body { get; set; } = "";
    }
}
