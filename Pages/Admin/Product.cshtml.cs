using System.ComponentModel.DataAnnotations;
using BlackLaceResin.Domain;
using BlackLaceResin.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BlackLaceResin.Pages.Admin;

[Authorize]
[RequestSizeLimit(16 * 1024 * 1024)]
public class ProductModel(CatalogRepository catalog, ImageProcessor imageProcessor) : PageModel
{
    public class ProductInput : IValidatableObject
    {
        [Required, StringLength(200)] public string Title { get; set; } = string.Empty;
        [Required, Range(typeof(decimal), "0", "100000")] public decimal? Price { get; set; }
        [StringLength(1000)] public string? Materials { get; set; }
        [StringLength(500)] public string? Dimensions { get; set; }
        [Required, StringLength(10000)] public string Description { get; set; } = string.Empty;
        [Required, Range(0, 100000)] public int? Quantity { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (Price.HasValue && (decimal.GetBits(Price.Value)[3] >> 16 & 0x7f) > 2)
                yield return new ValidationResult("Price must have at most two decimal places.", [nameof(Price)]);
        }
    }

    [BindProperty] public ProductInput Input { get; set; } = new();
    public Product? Product { get; private set; }

    public IActionResult OnGet(int? id)
    {
        if (id is null) return Page();
        if (!LoadProduct(id.Value, true)) return NotFound();
        return Page();
    }

    public IActionResult OnPost(int? id)
    {
        if (id is not null && !LoadProduct(id.Value, false)) return NotFound();
        if (!ModelState.IsValid) return Page();

        var productId = catalog.SaveProduct(id, Input.Title, decimal.ToInt32(Input.Price!.Value * 100),
            Input.Materials ?? "", Input.Dimensions ?? "", Input.Description, Input.Quantity!.Value);
        return RedirectToPage(new { id = productId });
    }

    public IActionResult OnPostUpload(int id, IFormFile? image, string? imageDescription)
    {
        ModelState.Clear();
        if (!LoadProduct(id, true)) return NotFound();
        if (image is null)
            ModelState.AddModelError(string.Empty, "Choose an image to upload.");
        if (imageDescription?.Length > 500)
            ModelState.AddModelError(string.Empty, "Image description must be at most 500 characters.");
        if (!ModelState.IsValid) return Page();

        ProcessedImage processed;
        try
        {
            processed = AdminImageUpload.Process(imageProcessor, image!, imageDescription ?? string.Empty);
        }
        catch (Exception exception) when (AdminImageUpload.IsInvalidImage(exception))
        {
            ModelState.AddModelError(string.Empty, "The image could not be uploaded. Choose a valid image under 15 MB.");
            return Page();
        }

        catalog.AddProductImage(id, processed);
        return RedirectToPage(new { id });
    }

    public IActionResult OnPostRemoveImage(int id, int imageId)
    {
        if (!LoadProduct(id, false) || !Product!.Photos.Any(photo => photo.Id == imageId)) return NotFound();
        catalog.RemoveProductImage(id, imageId);
        return RedirectToPage(new { id });
    }

    public IActionResult OnPostFeatureImage(int id, int imageId)
    {
        if (!LoadProduct(id, false) || !Product!.Photos.Any(photo => photo.Id == imageId)) return NotFound();
        catalog.SetFeaturedImage(id, imageId);
        return RedirectToPage(new { id });
    }

    public IActionResult OnPostArchive(int id) => SetArchived(id, true);
    public IActionResult OnPostRestore(int id) => SetArchived(id, false);

    private IActionResult SetArchived(int id, bool archived)
    {
        if (!LoadProduct(id, false)) return NotFound();
        catalog.SetArchived(id, archived);
        return RedirectToPage(new { id });
    }

    private bool LoadProduct(int id, bool populateInput)
    {
        Product = catalog.GetById(id, includeArchived: true);
        if (Product is null) return false;
        if (populateInput)
        {
            Input = new ProductInput
            {
                Title = Product.Title, Price = Product.PriceCents / 100m, Materials = Product.Materials,
                Dimensions = Product.Dimensions, Description = Product.Description, Quantity = Product.Quantity
            };
        }
        return true;
    }
}
