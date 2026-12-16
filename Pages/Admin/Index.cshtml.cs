using BlackLaceResin.Domain;
using BlackLaceResin.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BlackLaceResin.Pages.Admin;

[Authorize]
public class IndexModel(CatalogRepository catalog) : PageModel
{
    public IReadOnlyList<Product> Products { get; private set; } = [];

    public void OnGet() => Products = catalog.GetAll(includeArchived: true);
}
