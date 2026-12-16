using BlackLaceResin.Domain;
using BlackLaceResin.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BlackLaceResin.Pages;

public class PieceModel(CatalogRepository catalog) : PageModel
{
    public Product Product { get; private set; } = null!;

    public IActionResult OnGet(int id)
    {
        var product = catalog.GetById(id);
        if (product is null) return NotFound();
        Product = product;
        return Page();
    }
}
