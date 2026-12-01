using Linkivi.Modularity;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;

namespace Linkivi.Screens.Player;

/// <summary>
/// The screen behind a request of the player, found by its token across organizations (ADR 0010,
/// noted exception); the request then works in the screen's organization.
/// </summary>
internal sealed class PlayerSession(ScreensDbContext db, CurrentOrganization organization)
{
    public async Task<Screen?> ScreenAsync(HttpContext http, CancellationToken cancellationToken)
    {
        if (SecretOf(http) is not { } secret)
        {
            return null;
        }

        var hash = ScreenTokens.Hash(secret);
        var screen = await db.Screens.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(s => s.TokenHash == hash, cancellationToken).ConfigureAwait(false);
        if (screen is not null)
        {
            organization.Enter(screen.OrganizationId);
        }

        return screen;
    }

    public static string? SecretOf(HttpContext http)
    {
        var header = http.Request.Headers[HeaderNames.Authorization].ToString();
        const string Bearer = "Bearer ";
        return header.StartsWith(Bearer, StringComparison.OrdinalIgnoreCase) && header.Length > Bearer.Length
            ? header[Bearer.Length..].Trim()
            : null;
    }
}
