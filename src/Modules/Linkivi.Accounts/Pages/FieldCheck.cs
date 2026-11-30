using System.Globalization;
using System.Net.Mail;
using Microsoft.Extensions.Localization;

namespace Linkivi.Accounts.Pages;

/// <summary>The form checks shared by the account pages. Each returns the error to show, or null.</summary>
internal sealed class FieldCheck(IStringLocalizer<AuthText> text)
{
    public const int PasswordMin = 8;
    public const int PasswordMax = 128;

    public string? Required(string? value, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? text["Required"].Value
        : value.Trim().Length > maxLength ? string.Format(CultureInfo.CurrentCulture, text["TooLong"], maxLength)
        : null;

    public string? Email(string? value) =>
        string.IsNullOrWhiteSpace(value) ? text["Required"].Value
        : MailAddress.TryCreate(value.Trim(), out var address) && address.Address == value.Trim() ? null
        : text["InvalidEmail"].Value;

    public string? NewPassword(string? value) =>
        value is { Length: >= PasswordMin and <= PasswordMax } ? null : text["PasswordRules"].Value;
}
