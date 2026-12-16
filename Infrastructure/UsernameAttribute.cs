using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace BlackLaceResin.Infrastructure;

public sealed class UsernameAttribute : ValidationAttribute
{
    public UsernameAttribute() : base("Enter an email address or a username using letters, numbers, periods, underscores and hyphens.") { }

    public override bool IsValid(object? value)
    {
        if (value is not string username || string.IsNullOrEmpty(username)) return true;
        if (Regex.IsMatch(username, @"\A[A-Za-z0-9._-]+\z")) return true;
        return !username.Any(char.IsWhiteSpace) && new EmailAddressAttribute().IsValid(username);
    }
}
