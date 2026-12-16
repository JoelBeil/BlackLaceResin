using BlackLaceResin.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BlackLaceResin.Pages.Admin;

[Authorize]
public class MessagesModel(CatalogRepository catalog) : PageModel
{
    public sealed record MessageRow(int Id, string ProductTitle, string Name, string Email, string Message, string CreatedUtc);
    public IReadOnlyList<MessageRow> Messages { get; private set; } = [];

    public void OnGet() => Messages = catalog.GetRequests()
        .Select(request => new MessageRow(request.Id, request.ProductTitle, request.Name, request.Email, request.Message, request.CreatedUtc))
        .ToList();

    public IActionResult OnPostDelete(int id)
    {
        catalog.DeleteRequest(id);
        return RedirectToPage();
    }
}
