using Linkivi.Google.Contracts;
using Linkivi.Playlists.Contracts;

namespace Linkivi.Google;

/// <summary>The applications of the Store that share the company's Google account (applications.md, rule 121).</summary>
internal static class GoogleApplications
{
    public static string Of(GoogleFileKind kind) => kind switch
    {
        GoogleFileKind.Sheets => IInstalledApplications.GoogleSheets,
        GoogleFileKind.Docs => IInstalledApplications.GoogleDocs,
        GoogleFileKind.Drive => IInstalledApplications.GoogleDrive,
        _ => IInstalledApplications.GoogleSlides,
    };

    /// <summary>Those whose files are copied, then followed by « Mise à jour automatique » (rules 124, 129 and 130); a table is read instead.</summary>
    public static readonly IReadOnlyList<string> Copied = [IInstalledApplications.GoogleSlides, IInstalledApplications.GoogleDocs, IInstalledApplications.GoogleDrive];
}
