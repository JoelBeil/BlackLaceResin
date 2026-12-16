using System.ComponentModel.DataAnnotations;
using BlackLaceResin.Domain;
using BlackLaceResin.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace BlackLaceResin.Pages;

[EnableRateLimiting("requests")]
public class RequestModel(CatalogRepository catalog) : PageModel
{
    public Product Product { get; private set; } = null!;
    [BindProperty, Required, StringLength(100)] public string Name { get; set; } = "";
    [BindProperty, Required, EmailAddress, StringLength(254)] public string Email { get; set; } = "";
    [BindProperty, Required, StringLength(2000)] public string Message { get; set; } = "";
    [TempData] public string? Confirmation { get; set; }

    public IActionResult OnGet(int id)
    {
        var product = catalog.GetById(id);
        if (product is null || product.Quantity != 0) return NotFound();
        Product = product;
        return Page();
    }

    public IActionResult OnPost(int id)
    {
        var product = catalog.GetById(id);
        if (product is null || product.Quantity != 0) return NotFound();
        Product = product;
        if (!ModelState.IsValid) return Page();
        if (!catalog.AddRequest(id, Name, Email, Message))
        {
            ModelState.AddModelError(string.Empty, "This piece is no longer available for requests. Please return to the portfolio.");
            return Page();
        }
        Confirmation = "Your request has been sent to the artist. Thank you!";
        return RedirectToPage("/Portfolio");
    }
}
