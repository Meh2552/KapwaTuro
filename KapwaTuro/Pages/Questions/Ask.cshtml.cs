using System.ComponentModel.DataAnnotations;
using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Pages.Questions;

// Requires sign-in (see AuthorizePage in Program.cs). Asking is free: no points needed.
// The same page edits a question: /Questions/Ask/5
public class AskModel(AppDbContext db) : KtPageModel(db)
{
    [BindProperty] public AskInput Input { get; set; } = new();

    // the question being edited (null when asking a new one)
    [BindProperty(SupportsGet = true)] public int? Id { get; set; }
    public bool Editing => Id != null;

    public async Task<IActionResult> OnGetAsync(string? subject)
    {
        if (!Editing)
        {
            Input.Subject = subject ?? "";
            return Page();
        }

        var question = await Db.Questions.AsNoTracking().FirstOrDefaultAsync(q => q.Id == Id);
        if (question == null)
            return NotFound();
        if (question.AuthorId != CurrentUserId)
            return Forbid();

        Input.Title = question.Title;
        Input.Subject = question.Subject;
        Input.GradeLevel = question.GradeLevel;
        Input.Body = question.Body;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        // when editing, first make sure it's your question
        Question? old = null;
        if (Editing)
        {
            old = await Db.Questions.FirstOrDefaultAsync(q => q.Id == Id);
            if (old == null)
                return NotFound();
            if (old.AuthorId != CurrentUserId)
                return Forbid();
        }

        if (!Catalog.Subjects.Contains(Input.Subject))
            ModelState.AddModelError("Input.Subject", "Pick a subject.");
        if (!Catalog.GradeLevels.Contains(Input.GradeLevel))
            ModelState.AddModelError("Input.GradeLevel", "Pick your grade level.");
        if (!ModelState.IsValid) return Page();

        if (old != null)
        {
            bool changed = old.Title != Input.Title.Trim() || old.Body != Input.Body.Trim()
                           || old.Subject != Input.Subject || old.GradeLevel != Input.GradeLevel;
            if (changed)
            {
                old.Title = Input.Title.Trim();
                old.Body = Input.Body.Trim();
                old.Subject = Input.Subject;
                old.GradeLevel = Input.GradeLevel;
                old.EditedAt = DateTime.Now;
                await Db.SaveChangesAsync();
            }
            Flash(changed ? "Your question was updated." : "Nothing was changed.");
            return RedirectToPage("/Questions/Details", new { id = old.Id });
        }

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
