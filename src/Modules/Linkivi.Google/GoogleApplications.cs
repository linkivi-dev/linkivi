using Linkivi.Google.Contracts;
using Linkivi.Playlists.Contracts;

namespace Linkivi.Google;

/// <summary>The applications of the Store that share the company's Google account (applications.md, rule 121).</summary>
internal static class GoogleApplications
{
    public static string Of(GoogleFileKind kind) => kind switch
    {
        GoogleFileKind.Sheets => IInstalledApplications.GoogleSheets,
        _ => IInstalledApplications.GoogleSlides,
    };

    /// <summary>Whether one of them at least is installed and on: the account can then be connected and its files chosen.</summary>
    public static async Task<bool> AnyGoogleOnAsync(this IInstalledApplications applications, CancellationToken cancellationToken)
    {
        foreach (var application in IInstalledApplications.GoogleApplications)
        {
            if (await applications.IsOnAsync(application, cancellationToken).ConfigureAwait(false))
            {
                return true;
            }
        }

        return false;
    }
}
