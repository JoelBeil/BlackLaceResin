using System.ComponentModel.DataAnnotations;
using BlackLaceResin.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BlackLaceResin.Pages.Admin;

[Authorize]
[RequestSizeLimit(16 * 1024 * 1024)]
public class ContentModel(CatalogRepository catalog, ImageProcessor imageProcessor) : PageModel
{
    public class ContentInput
    {
        [Required, StringLength(200)] public string Title { get; set; } = string.Empty;
        [Required, StringLength(20000)] public string Body { get; set; } = string.Empty;
        [StringLength(500)] public string? ImageDescription { get; set; }
    }

    [BindProperty] public ContentInput Input { get; set; } = new();
    [BindProperty] public IFormFile? Image { get; set; }
    public string Key { get; private set; } = string.Empty;
    public int? ImageId { get; private set; }

    public IActionResult OnGet(string? key)
    {
        if (!Load(key, true)) return NotFound();
        return Page();
    }

    public IActionResult OnPost(string? key)
    {
        if (!Load(key, false)) return NotFound();
        if (Image is not null && Key != "home")
            ModelState.AddModelError(string.Empty, "Only the home page can have an image.");
        if (!ModelState.IsValid) return Page();

        if (Image is not null)
        {
            ProcessedImage processed;
            try
            {
                processed = AdminImageUpload.Process(imageProcessor, Image, Input.ImageDescription ?? string.Empty);
            }
            catch (Exception exception) when (AdminImageUpload.IsInvalidImage(exception))
            {
                ModelState.AddModelError(string.Empty, "The image could not be uploaded. Choose a valid image under 15 MB.");
                return Page();
            }
            ImageId = catalog.AddSiteImage(processed);
        }

        catalog.SaveContent(Key, Input.Title, Input.Body, ImageId);
        return RedirectToPage(new { key = Key });
    }

    private bool Load(string? key, bool populateInput)
    {
        if (key is not ("home" or "about" or "privacy")) return false;
        Key = key;
        var content = catalog.GetContent(key);
        if (content is not null)
        {
            ImageId = content.ImageId;
            if (populateInput) Input = new ContentInput { Title = content.Title, Body = content.Body };
        }
        return true;
    }
}
