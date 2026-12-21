using Linkivi.Modularity;

namespace Linkivi.Immich;

/// <summary>The Immich server of an organization (ADR 0039): at most one. The API key is kept protected, never in clear.</summary>
internal sealed class ImmichAccount : IOrganizationOwned
{
    public const int AddressMaxLength = 500;

    public const int NameMaxLength = 200;

    public Guid OrganizationId { get; set; }

    /// <summary>« https://photos.horizon-sa.ch », without a final « / » nor « /api ».</summary>
    public string Address { get; set; } = "";

    /// <summary>Protected by ASP.NET Data Protection (<see cref="ImmichAccountService"/>).</summary>
    public string ApiKey { get; set; } = "";

    /// <summary>The last 4 characters of the key, the only part ever shown again.</summary>
    public string KeyEnd { get; set; } = "";

    /// <summary>The name of the Immich account the key belongs to.</summary>
    public string UserName { get; set; } = "";

    /// <summary>« 4.0.0 », as the server gave it at the connection.</summary>
    public string Version { get; set; } = "";

    public DateTimeOffset ConnectedAt { get; set; }

    /// <summary>The member who connected it.</summary>
    public Guid ConnectedBy { get; set; }

    /// <summary>When Immich refused the key (deleted or expired): the server is to reconnect (connexions.md, rule 15).</summary>
    public DateTimeOffset? LostAt { get; set; }
}

/// <summary>« Mise à jour automatique » of a company (applications.md, rule 117): on when there is no row.</summary>
internal sealed class ImmichPreference : IOrganizationOwned
{
    public Guid OrganizationId { get; set; }

    public bool AutoUpdate { get; set; } = true;
}
