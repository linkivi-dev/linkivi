namespace Linkivi.Playlists.Contracts;

/// <summary>
/// The applications the organization has installed and on (applications.md, rule 16): a widget or an element of an application is offered
/// only while it is (rule 17 bis).
/// </summary>
public interface IInstalledApplications
{
    /// <summary>The Flux RSS application, as named in the published contents (<see cref="PublishedContent.Rss"/>).</summary>
    const string Rss = PublishedContent.Rss;

    /// <summary>The Météo application, installed from the Store (applications.md, rules 61 to 63).</summary>
    const string Weather = "weather";

    /// <summary>The Canva application, installed from the Store (applications.md, rules 85 to 97).</summary>
    const string Canva = "canva";

    /// <summary>The Immich application, installed from the Store (applications.md, rules 103 to 119).</summary>
    const string Immich = "immich";

    /// <summary>The Google Slides application, installed from the Store (applications.md, rules 120 to 130).</summary>
    const string GoogleSlides = "google-slides";

    /// <summary>The Google Sheets application, installed from the Store (applications.md, rules 120, 121 and 128).</summary>
    const string GoogleSheets = "google-sheets";

    /// <summary>The Google Docs application, installed from the Store (applications.md, rules 120, 121 and 129).</summary>
    const string GoogleDocs = "google-docs";

    /// <summary>The Google Drive application, installed from the Store (applications.md, rules 120, 121 and 130).</summary>
    const string GoogleDrive = "google-drive";

    /// <summary>The Page HTML application, installed from the Store, not offered with Essentiel (applications.md, rules 139 to 150).</summary>
    const string HtmlPage = PublishedContent.HtmlPage;

    /// <summary>The applications that share the company's Google account (applications.md, rule 121).</summary>
    static readonly IReadOnlyList<string> GoogleApplications = [GoogleSlides, GoogleSheets, GoogleDocs, GoogleDrive];

    Task<bool> IsOnAsync(string application, CancellationToken cancellationToken = default);
}
