using System.Globalization;
using System.Security.Claims;
using BlackLaceResin.Domain;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace BlackLaceResin.Infrastructure;

public static class AccountSignIn
{
    public static ClaimsPrincipal CreatePrincipal(SiteUser user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, user.Username)
        };
        if (user.IsAdmin) claims.Add(new Claim(ClaimTypes.Role, "Admin"));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }
}
