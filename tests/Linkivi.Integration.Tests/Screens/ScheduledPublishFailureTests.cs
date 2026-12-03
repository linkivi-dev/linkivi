using Linkivi.Accounts.Contracts;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Contracts;
using Linkivi.Screens;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScheduleSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>A publication refused at its moment, and what another publication leaves alone (spec ecrans.md, rules 21, 25 and 28).</summary>
public class ScheduledPublishFailureTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";
    private const string Lea = "lea@horizon-sa.test";

    [Fact]
    public async Task The_failure_of_a_removed_author_is_journaled_and_stays_until_one_of_its_screens_is_published()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var account = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, account);
        var zone = Zone((await SettingsAsync(host, account)).TimeZone);
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var siege = await AddZoneAsync(host, horizon, "Siège");
        var membership = await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Atlas"), MemberRole.Editor, siege);
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Lea, "Lea"), MemberRole.Editor, accueil);
        var owner = await host.SignedInClientAsync(Owner);
        var (hall, _) = await PairAsync(host, owner, "Hall", accueil);
        var (salle, _) = await PairAsync(host, owner, "Salle de réunion", siege);
        await SaveAsync(owner, salle, await ScreenVersionAsync(host, horizon, salle), "Salle 2", siege, null);
        var at = Tomorrow();
        var publication = PublicationOf(await ScheduleAsync(await host.SignedInClientAsync(Paul), at, zone));
        await PostAsync(owner, $"/organization/members?remove={membership}", "remove-member");

        await RunAsync(host, at.AddMinutes(1));
        var failed = await PublicationAsync(host, horizon, publication);
        await SaveAsync(owner, hall, await ScreenVersionAsync(host, horizon, hall), "Hall 2", accueil, null);
        await PublishScreensAsync(await host.SignedInClientAsync(Lea));
        var untouched = await PublicationAsync(host, horizon, publication);

        Assert.Equal(PublicationState.Failed, failed.State);
        Assert.Equal(PublicationFailure.NotAllowed, failed.Failure);
        Assert.Contains("PublicationFailed", await JournalAsync(host, horizon));
        Assert.Equal(PublicationState.Failed, untouched.State);
        Assert.Contains("pas pu se faire", await PageAsync(owner, "/"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_playlist_shown_outside_the_author_zones_at_the_moment_fails_the_publication()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var account = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, account);
        var zone = Zone((await SettingsAsync(host, account)).TimeZone);
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var siege = await AddZoneAsync(host, horizon, "Siège");
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Atlas"), MemberRole.Editor, accueil);
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, _) = await PublishedPlaylistAsync(host, owner, horizon, "Noël", "Sapin");
        var (hall, _) = await PairAsync(host, owner, "Hall", accueil, playlist);
        await AddAsync(owner, playlist, await VersionAsync(host, horizon, playlist), await ImagesAsync(host, owner, horizon, "Neige"));
        var at = Tomorrow();
        var publication = PublicationOf(await ScheduleAsync(await host.SignedInClientAsync(Paul), at, zone));
        await PairAsync(host, owner, "Salle de réunion", siege, playlist);

        await RunAsync(host, at.AddMinutes(1));
        var failed = await PublicationAsync(host, horizon, publication);

        Assert.Equal(PublicationState.Failed, failed.State);
        Assert.Equal(PublicationFailure.OutOfScope, failed.Failure);
        Assert.Equal("Salle de réunion", failed.Outside);
        Assert.Null(await ScheduledForAsync(host, horizon, hall));
    }

    [Fact]
    public async Task A_screen_held_by_a_scheduled_playlist_is_not_scheduled_again_and_a_moved_publication_waits_for_its_new_moment()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var account = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, account);
        var zone = Zone((await SettingsAsync(host, account)).TimeZone);
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, _) = await PublishedPlaylistAsync(host, owner, horizon, "Noël", "Sapin");
        await PairAsync(host, owner, "Accueil 1", accueil, playlist);
        await AddAsync(owner, playlist, await VersionAsync(host, horizon, playlist), await ImagesAsync(host, owner, horizon, "Neige"));
        var at = Tomorrow().AddHours(2);
        var first = PublicationOf(await ScheduleAsync(owner, at, zone));
        var (hall, _) = await PairAsync(host, owner, "Hall", accueil);
        await SaveAsync(owner, hall, await ScreenVersionAsync(host, horizon, hall), "Hall", accueil, playlist);

        await ScheduleAsync(owner, Tomorrow(), zone);
        var count = await InScreensAsync(host, horizon, db => db.Publications.CountAsync(TestContext.Current.CancellationToken));
        await using var scope = host.Request();
        await scope.ServiceProvider.GetRequiredService<IActingPerson>().EnterAsync(account, horizon, TestContext.Current.CancellationToken);
        var early = await scope.ServiceProvider.GetRequiredService<ScreenPublishing>()
            .PublishScheduledAsync(first, at.AddMinutes(-1), TestContext.Current.CancellationToken);

        Assert.Equal(1, count);
        Assert.Null(await ScheduledForAsync(host, horizon, hall));
        Assert.Equal(ScreenOutcome.NotFound, early.Outcome);
        Assert.Equal(PublicationState.Planned, (await PublicationAsync(host, horizon, first)).State);
    }
}
