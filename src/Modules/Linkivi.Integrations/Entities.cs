namespace Linkivi.Integrations;

/// <summary>
/// A provider as the console set it: a setting of the platform, not of a company, so it has no organization (ADR 0035). The row
/// exists once the provider is plugged, or once its switches are changed while the server's configuration gives its credentials.
/// </summary>
public sealed class PluggedProvider
{
    public const int KeyMaxLength = 40;

    public const int IdMaxLength = 500;

    public const int ShortIdMaxLength = 40;

    public required string Key { get; set; }

    public string? ClientId { get; set; }

    /// <summary>The client secret, or Apple's private key, protected by ASP.NET Data Protection: never shown nor written to a log.</summary>
    public string? Secret { get; set; }

    /// <summary>Apple only: the team id and the key id.</summary>
    public string? TeamId { get; set; }

    public string? KeyId { get; set; }

    public bool SignInOn { get; set; } = true;

    public bool AppsOn { get; set; } = true;

    public DateTimeOffset? PluggedAt { get; set; }

    public DateTimeOffset? SecretSavedAt { get; set; }

    /// <summary>The provider refused the saved credentials at the last test (« Identifiants refusés », rule 10).</summary>
    public bool Refused { get; set; }

    public DateTimeOffset? CheckedAt { get; set; }

    /// <summary>Stripe only (ADR 0038): the signing secret of the webhook Linkivi created, protected like <see cref="Secret"/>.</summary>
    public string? SigningSecret { get; set; }

    /// <summary>Stripe only: the key is of the live mode (real payments).</summary>
    public bool Live { get; set; }

    /// <summary>Stripe only: the account's name, as Stripe gives it; <see cref="ClientId"/> holds its id.</summary>
    public string? AccountName { get; set; }

    public string? WebhookId { get; set; }

    public string? PortalId { get; set; }

    public DateTimeOffset? WebhookCreatedAt { get; set; }

    public DateTimeOffset? LastNoticeAt { get; set; }

    /// <summary>The object store of the media only (ADR 0041): its address, region and bucket; <see cref="ClientId"/> holds the access key.</summary>
    public string? Address { get; set; }

    public string? Region { get; set; }

    public string? Bucket { get; set; }

    public bool HasCredentials => ClientId is { Length: > 0 } && Secret is { Length: > 0 };
}

/// <summary>A line of the journal of a provider (rule 15): who did what, when, never a value.</summary>
public sealed class ProviderEvent
{
    public const int ActionMaxLength = 30;

    public const int ByMaxLength = 256;

    public Guid Id { get; set; }

    public required string ProviderKey { get; set; }

    public ProviderAction Action { get; set; }

    /// <summary>The e-mail of the Linkivi team's account.</summary>
    public required string By { get; set; }

    public DateTimeOffset At { get; set; }
}

public enum ProviderAction
{
    Plugged,
    ClientIdChanged,
    SecretReplaced,
    SignInOn,
    SignInOff,
    AppsOn,
    AppsOff,
    Unplugged,

    /// <summary>An added provider (rule 17): « Ajouter », then « Supprimer le fournisseur ».</summary>
    Added,
    Deleted,

    /// <summary>Stripe: Linkivi created the webhook and the customer portal (ADR 0038).</summary>
    WebhookCreated,

    /// <summary>The object store of the media (ADR 0041): Linkivi let browsers and screens read the signed addresses (CORS).</summary>
    BrowsersAllowed,

    /// <summary>The media on the disk began moving to the object store, or the move was paused.</summary>
    MoveStarted,
    MovePaused,
}
