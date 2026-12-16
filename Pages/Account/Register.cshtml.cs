using System.ComponentModel.DataAnnotations;
using BlackLaceResin.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace BlackLaceResin.Pages.Account;

[EnableRateLimiting("registration")]
public class RegisterModel(UserRepository users) : PageModel
{
    [BindProperty, Required, StringLength(254, MinimumLength = 3), Username]
    public string Username { get; set; } = "";

    [BindProperty, Required, StringLength(128, MinimumLength = 12), DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [BindProperty, Required, Compare(nameof(Password), ErrorMessage = "Passwords do not match."), DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        var user = users.Register(Username, Password);
        if (user is null)
        {
            ModelState.AddModelError(nameof(Username), "That username is already in use.");
            return Page();
        }
        await HttpContext.SignInAsync(AccountSignIn.CreatePrincipal(user));
        return RedirectToPage(user.IsAdmin ? "/Admin/Index" : "/Index");
    }
}
