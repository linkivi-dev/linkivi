using Linkivi.Modularity;

namespace Linkivi.Canva;

/// <summary>The Canva account of an organization (ADR 0034): at most one. The refresh token is kept protected, never in clear.</summary>
internal sealed class CanvaAccount : IOrganizationOwned
{
    public const int NameMaxLength = 200;

    public const int IdMaxLength = 100;

    public Guid OrganizationId { get; set; }

    public string UserId { get; set; } = "";

    public string TeamId { get; set; } = "";

    public string DisplayName { get; set; } = "";

    /// <summary>Protected by ASP.NET Data Protection (<see cref="CanvaAccountService"/>).</summary>
    public string RefreshToken { get; set; } = "";

    public DateTimeOffset ConnectedAt { get; set; }

    /// <summary>The member who connected it.</summary>
    public Guid ConnectedBy { get; set; }

    /// <summary>When Canva refused the refresh token (access withdrawn or expired): the account is to reconnect (ADR 0036).</summary>
    public DateTimeOffset? LostAt { get; set; }

    /// <summary>Canva lets Linkivi read the folders (« folder:read »): false for an account connected before the folders, to reconnect once (rule 100).</summary>
    public bool ReadsFolders { get; set; }
}
