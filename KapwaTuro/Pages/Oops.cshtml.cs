using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace KapwaTuro.Pages;

// Shown instead of a blank page when something isn't found (see Program.cs)
[IgnoreAntiforgeryToken]
public class OopsModel : PageModel
{
    [BindProperty(SupportsGet = true)] public int Code { get; set; } = 404;
}
