namespace Linkivi.Playlists.Contracts;

/// <summary>
/// The applications the organization has installed and on (applications.md, rule 16): a widget or an element of an application is offered
/// only while it is (rule 17 bis).
/// </summary>
public interface IInstalledApplications
{
    /// <summary>The Flux RSS application, as named in the published contents (<see cref="PublishedContent.Rss"/>).</summary>
    const string Rss = PublishedContent.Rss;

    Task<bool> IsOnAsync(string application, CancellationToken cancellationToken = default);
}
