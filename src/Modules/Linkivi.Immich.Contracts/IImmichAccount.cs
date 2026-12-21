namespace Linkivi.Immich.Contracts;

/// <summary>
/// The Immich server of the current organization (connexions.md, rules 11 to 15; ADR 0039): its address and an API key of an Immich account,
/// one per company, read only by Linkivi.
/// </summary>
public interface IImmichAccount
{
    /// <summary>The rights the key needs, all of them to read (applications.md, rule 104).</summary>
    static readonly IReadOnlyList<string> Rights = ["album.read", "asset.read", "asset.view", "asset.download", "user.read"];

    /// <summary>The server the organization connected; null when none.</summary>
    Task<ImmichAccountView?> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>« Tester » (rule 105): tries the address and the key, and keeps nothing. Owner and administrators only.</summary>
    Task<ImmichTest> TestAsync(string? address, string? key, CancellationToken cancellationToken = default);

    /// <summary>« Connecter »: the same try, then the server replaces any other; nothing is kept when the try fails. Owner and administrators only.</summary>
    Task<ImmichTest> ConnectAsync(string? address, string? key, CancellationToken cancellationToken = default);

    /// <summary>« Déconnecter » (connexions.md, rule 14): forgets the server; nothing else is erased. Owner and administrators only.</summary>
    Task DisconnectAsync(CancellationToken cancellationToken = default);

    /// <summary>« Mise à jour automatique » (applications.md, rule 117): on unless turned off.</summary>
    Task<bool> AutoUpdateAsync(CancellationToken cancellationToken = default);

    /// <summary>Turns « Mise à jour automatique » on or off; on again at each installation. Owner and administrators only.</summary>
    Task SetAutoUpdateAsync(bool enabled, CancellationToken cancellationToken = default);
}

/// <summary>The server as Réglages › Applications shows it (applications.md, rule 106).</summary>
public sealed record ImmichAccountView(string Address, string UserName, string Version, string KeyEnd, DateTimeOffset ConnectedAt, string ConnectedBy)
{
    /// <summary>Immich refused the key (deleted or expired): « À reconnecter » (connexions.md, rule 15).</summary>
    public bool Lost { get; init; }
}

/// <summary>What « Tester » or « Connecter » found (applications.md, rule 105).</summary>
public sealed record ImmichTest(ImmichProblem? Problem, string UserName = "", string Version = "", int Albums = 0)
{
    /// <summary>The rights the key lacks, for <see cref="ImmichProblem.MissingRights"/>.</summary>
    public IReadOnlyList<string> Missing { get; init; } = [];

    /// <summary>The try succeeded: « Connexion réussie ».</summary>
    public bool Ok => Problem is null;
}

/// <summary>Why a server is refused; each has its message in the connect window.</summary>
public enum ImmichProblem
{
    /// <summary>Empty, badly written, not https, or on a local network.</summary>
    Address,

    /// <summary>No answer from the Internet, a certificate not valid, or not an Immich server.</summary>
    Unreachable,

    /// <summary>Immich refused the key.</summary>
    KeyRefused,

    /// <summary>The key lacks some of <see cref="IImmichAccount.Rights"/>.</summary>
    MissingRights,

    /// <summary>Immich before version 3.</summary>
    TooOld,
}
