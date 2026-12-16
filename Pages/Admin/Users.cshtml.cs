using BlackLaceResin.Domain;
using BlackLaceResin.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BlackLaceResin.Pages.Admin;

[Authorize(Policy = "Administrator")]
public class UsersModel(UserRepository users) : PageModel
{
    public IReadOnlyList<SiteUser> Users { get; private set; } = [];
    [TempData] public string? StatusMessage { get; set; }

    public void OnGet() => Users = users.GetAll();

    public IActionResult OnPostPromote(long id)
    {
        if (!users.Promote(id)) return NotFound();
        StatusMessage = "Administrator access granted.";
        return RedirectToPage();
    }
}
