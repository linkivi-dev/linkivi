using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists;
using Linkivi.Screens;
using Linkivi.Ui;

namespace Linkivi.Host.Components.Home;

/// <summary>The next step of « Pour commencer » for the signed-in person (spec accueil.md, rule 15).</summary>
public sealed class GettingStarted(ISignedInPerson person, IScreenOverview screens, IPlaylistOverview playlists, TimeProvider clock) : IGettingStarted
{
    public async Task<StartStep?> NextAsync(CancellationToken cancellationToken = default)
    {
        if (person.Organization?.Role is not (MemberRole.Owner or MemberRole.Admin or MemberRole.Editor)
            || (await screens.ReadAsync(cancellationToken).ConfigureAwait(false)).Total > 0)
        {
            return null;
        }

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        return (await playlists.ReadAsync(today, cancellationToken).ConfigureAwait(false)).Count == 0 ? StartStep.CreatePlaylist : StartStep.ConnectScreen;
    }
}
