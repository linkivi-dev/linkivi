namespace Linkivi.Playlists.Contracts;

/// <summary>
/// The applications the organization has installed and on (applications.md, rule 16): a widget or an element of an application is offered
/// only while it is (rule 17 bis).
/// </summary>
public interface IInstalledApplications
{
    /// <summary>The Flux RSS application, as named in the published contents (<see cref="PublishedContent.Rss"/>).</summary>
    const string Rss = PublishedContent.Rss;

    /// <summary>Découpage d'écran: scenes split in 2 or 3 parts (scenes.md, rule 2; ADR 0027). Off until installed.</summary>
    const string Split = "screen-split";

    /// <summary>The applications that need the scenes: while one is on, the Scènes menu shows (scenes.md, rule 1).</summary>
    static readonly IReadOnlyList<string> NeedScenes = [Split];

    Task<bool> IsOnAsync(string application, CancellationToken cancellationToken = default);
}

/// <summary>
/// Asked before an application is turned off (scenes.md, rule 17): another module names what still needs it, and the switch is refused.
/// </summary>
public interface IApplicationGuard
{
    /// <summary>The names of what needs <paramref name="application"/> on; empty when it may be turned off.</summary>
    Task<IReadOnlyList<string>> NeedsAsync(string application, CancellationToken cancellationToken = default);
}
