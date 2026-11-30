using Microsoft.AspNetCore.Identity;

namespace Linkivi.Accounts.Data;

/// <summary>A person who can sign in. Identity keeps the e-mail, password hash and lockout.</summary>
public sealed class Account : IdentityUser<Guid>
{
    public const int DisplayNameMaxLength = 100;

    public required string DisplayName { get; set; }

    public required string Language { get; set; }

    public bool IsSuperAdmin { get; set; }

    public Guid? LastOrganizationId { get; set; }
}
