using System.ComponentModel.DataAnnotations;
using BlackLaceResin.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace BlackLaceResin.Pages.Admin;

[AllowAnonymous]
[EnableRateLimiting("login")]
public class LoginModel(UserRepository users) : PageModel
{
    [BindProperty, Required, StringLength(254)] public string Username { get; set; } = string.Empty;
    [BindProperty, Required, StringLength(128)] public string Password { get; set; } = string.Empty;
    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        var user = users.Authenticate(Username, Password);
        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "Invalid username or password.");
            return Page();
        }
        await HttpContext.SignInAsync(AccountSignIn.CreatePrincipal(user));
        if (Url.IsLocalUrl(ReturnUrl)) return LocalRedirect(ReturnUrl!);
        return RedirectToPage(user.IsAdmin ? "/Admin/Index" : "/Index");
    }
}
