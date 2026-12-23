using Linkivi.Accounts.Contracts;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>Rule 10 of listes.md: a change refused because the list moved can be asked again at once on the list as it is now.</summary>
public class PlaylistChangesTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task A_refused_change_passes_when_asked_again_on_the_version_of_now()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Accueil");
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(horizon);
        var db = scope.ServiceProvider.GetRequiredService<PlaylistsDbContext>();
        var changes = new PlaylistChanges(db, new PlaylistAccess(new Editor(horizon)), scope.ServiceProvider.GetRequiredService<IActivityJournal>(), TimeProvider.System);

        var refused = await changes.ApplyAsync(id, 1, Rename, cancellationToken: TestContext.Current.CancellationToken);
        await InPlaylistsAsync(host, horizon, other => other.Playlists.Where(p => p.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.DraftRevision, p => p.DraftRevision + 1), TestContext.Current.CancellationToken));
        var now = await InPlaylistsAsync(host, horizon, other => other.Playlists.Where(p => p.Id == id).Select(p => p.Version).SingleAsync(TestContext.Current.CancellationToken));
        var again = await changes.ApplyAsync(id, now, Rename, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal((PlaylistOutcome.Changed, PlaylistOutcome.Done), (refused, again));
    }

    private static Task<PlaylistOutcome> Rename(Playlist playlist, List<PlaylistItem> items)
    {
        playlist.Name = "Hall";
        return Task.FromResult(PlaylistOutcome.Done);
    }

    private sealed class Editor(Guid organization) : ISignedInPerson
    {
        public AccountSummary? Account => null;

        public MembershipSummary? Suspended => null;

        public MembershipSummary? Organization => new(organization, "Horizon SA", MemberRole.Editor);
    }
}
