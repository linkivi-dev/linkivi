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

    /// <summary>Whether one of them, or of <paramref name="among"/>, at least is installed and on: the account can then be connected and its files chosen.</summary>
    public static async Task<bool> AnyGoogleOnAsync(
        this IInstalledApplications applications, CancellationToken cancellationToken, IReadOnlyList<string>? among = null)
    {
        foreach (var application in among ?? IInstalledApplications.GoogleApplications)
        {
            if (await applications.IsOnAsync(application, cancellationToken).ConfigureAwait(false))
            {
                return true;
            }
        }

        return false;
    }
}
