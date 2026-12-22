namespace Linkivi.Playlists.Contracts;

/// <summary>What the applications that share the company's Google account ask together (applications.md, rule 121).</summary>
public static class GoogleApplicationsOn
{
    /// <summary>Whether one of the Google applications, or of <paramref name="among"/>, at least is installed and on: the account can then be connected and its files chosen.</summary>
    public static async Task<bool> AnyGoogleOnAsync(
        this IInstalledApplications applications, CancellationToken cancellationToken, IReadOnlyList<string>? among = null)
    {
        ArgumentNullException.ThrowIfNull(applications);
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
