using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Contracts;
using Linkivi.Screens;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScheduleSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>Who schedules, moves and cancels, and a publication refused at its moment (spec ecrans.md, rules 22, 26 and 28).</summary>
public class ScheduledPublishRightsTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";
    private const string Lea = "lea@horizon-sa.test";

    [Fact]
    public async Task A_publication_its_author_can_no_longer_make_fails_whole_and_shows_until_the_next_publication()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var account = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, account);
        var zone = Zone((await SettingsAsync(host, account)).TimeZone);
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var siege = await AddZoneAsync(host, horizon, "Siège");
        var paul = await host.VerifiedAccountAsync(Paul, "Atlas");
        await AddMemberAsync(host, horizon, paul, MemberRole.Editor, accueil);
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, _) = await PublishedPlaylistAsync(host, owner, horizon, "Noël", "Sapin");
        var (hall, hallToken) = await PairAsync(host, owner, "Hall", accueil, playlist);
        await AddAsync(owner, playlist, await VersionAsync(host, horizon, playlist), await ImagesAsync(host, owner, horizon, "Neige"));
        var editor = await host.SignedInClientAsync(Paul);
        var at = Tomorrow();
        var publication = PublicationOf(await ScheduleAsync(editor, at, zone));
        await InAsync(host, horizon, async db =>
        {
            var membership = await db.Memberships.SingleAsync(m => m.AccountId == paul, TestContext.Current.CancellationToken);
            membership.ZoneIds = [siege];
            return await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        var ran = await RunAsync(host, at.AddMinutes(1));
        var failed = await PublicationAsync(host, horizon, publication);
        var home = await PageAsync(owner, "/");
        var screens = await PageAsync(owner, "/screens");
        await PublishScreensAsync(owner);
        var closed = await PublicationAsync(host, horizon, publication);
        var later = await PageAsync(owner, "/");

        Assert.Equal(1, ran);
        Assert.Equal(PublicationState.Failed, failed.State);
        Assert.Equal(PublicationFailure.NotAllowed, failed.Failure);
        Assert.Null(await ScheduledForAsync(host, horizon, hall));
        Assert.Contains("pas pu se faire", home, StringComparison.Ordinal);
        Assert.Contains("ne peut plus publier ces écrans.", home, StringComparison.Ordinal);
        Assert.Contains("publish-more", screens, StringComparison.Ordinal);
        Assert.Equal(PublicationState.Closed, closed.State);
        Assert.DoesNotContain("pas pu se faire", later, StringComparison.Ordinal);
        Assert.Equal(2, (await StateAsync(Device(host, hallToken))).Images.Count);
        Assert.Contains("PublicationFailed", await JournalAsync(host, horizon));
    }

    [Fact]
    public async Task An_editor_cannot_schedule_a_playlist_shown_outside_their_zones_nor_change_a_publication_beyond_them()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var account = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, account);
        var zone = Zone((await SettingsAsync(host, account)).TimeZone);
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var siege = await AddZoneAsync(host, horizon, "Siège");
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Atlas"), MemberRole.Editor, accueil);
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Lea, "Lea"), MemberRole.Viewer, accueil);
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, _) = await PublishedPlaylistAsync(host, owner, horizon, "Noël", "Sapin");
        await PairAsync(host, owner, "Hall", accueil, playlist);
        await PairAsync(host, owner, "Salle de réunion", siege, playlist);
        await AddAsync(owner, playlist, await VersionAsync(host, horizon, playlist), await ImagesAsync(host, owner, horizon, "Neige"));
        var editor = await host.SignedInClientAsync(Paul);
        var viewer = await host.SignedInClientAsync(Lea);

        var dialog = await PageAsync(editor, "/screens?schedule=new");
        var refused = await TextAsync(await ScheduleAsync(editor, Tomorrow(), zone));
        var none = await InScreensAsync(host, horizon, db => db.Publications.CountAsync(TestContext.Current.CancellationToken));
        var publication = PublicationOf(await ScheduleAsync(owner, Tomorrow(), zone));
        var editorPage = await PageAsync(editor, "/screens");
        var viewerPage = await PageAsync(viewer, "/screens");
        var viewerDialog = await PageAsync(viewer, "/screens?schedule=new");
        var cancel = await CancelAsync(editor, publication);
        var move = await PageAsync(editor, $"/screens?schedule={publication}");

        Assert.Contains("« Salle de réunion » diffuse aussi une liste à publier", dialog, StringComparison.Ordinal);
        Assert.Contains("« Salle de réunion » diffuse aussi une liste à publier", refused, StringComparison.Ordinal);
        Assert.Equal(0, none);
        Assert.Contains("schedule-bar", editorPage, StringComparison.Ordinal);
        Assert.DoesNotContain("cancel-publication", editorPage, StringComparison.Ordinal);
        Assert.Contains("schedule-bar", viewerPage, StringComparison.Ordinal);
        Assert.DoesNotContain("cancel-publication", viewerPage, StringComparison.Ordinal);
        Assert.DoesNotContain("publish-more", viewerPage, StringComparison.Ordinal);
        Assert.DoesNotContain("schedule-publication", viewerDialog, StringComparison.Ordinal);
        Assert.NotEqual(HttpStatusCode.Redirect, cancel.StatusCode);
        Assert.Equal(PublicationState.Planned, (await PublicationAsync(host, horizon, publication)).State);
        Assert.DoesNotContain("schedule-publication", move, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_service_publishes_each_organization_as_its_author_and_nobody_sees_another_organization()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizonAccount = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var atlasAccount = await host.VerifiedAccountAsync(Paul, "Atlas");
        var horizon = await OrganizationOfAsync(host, horizonAccount);
        var atlas = await OrganizationOfAsync(host, atlasAccount);
        var zone = Zone((await SettingsAsync(host, horizonAccount)).TimeZone);
        var claire = await host.SignedInClientAsync(Owner);
        var paul = await host.SignedInClientAsync(Paul);
        var (hall, hallToken) = await PairAsync(host, claire, "Hall Horizon", await AddZoneAsync(host, horizon, "Accueil"));
        var (lobby, lobbyToken) = await PairAsync(host, paul, "Lobby Atlas", await AddZoneAsync(host, atlas, "Entrée"));
        await SaveAsync(claire, hall, await ScreenVersionAsync(host, horizon, hall), "Hall Horizon 2", await ZoneIdAsync(host, horizonAccount, "Accueil"), null);
        await SaveAsync(paul, lobby, await ScreenVersionAsync(host, atlas, lobby), "Lobby Atlas 2", await ZoneIdAsync(host, atlasAccount, "Entrée"), null);
        var at = Tomorrow();
        var first = PublicationOf(await ScheduleAsync(claire, at, zone));
        var second = PublicationOf(await ScheduleAsync(paul, at, zone));

        var atlasPage = await PageAsync(paul, "/screens");
        var foreign = await CancelAsync(paul, first);
        var ran = await RunAsync(host, at.AddMinutes(1));

        Assert.DoesNotContain("Hall Horizon", atlasPage, StringComparison.Ordinal);
        Assert.NotEqual(HttpStatusCode.Redirect, foreign.StatusCode);
        Assert.Equal(2, ran);
        Assert.Equal(PublicationState.Done, (await PublicationAsync(host, horizon, first)).State);
        Assert.Equal(PublicationState.Done, (await PublicationAsync(host, atlas, second)).State);
        Assert.Equal("Hall Horizon 2", (await StateAsync(Device(host, hallToken))).Name);
        Assert.Equal("Lobby Atlas 2", (await StateAsync(Device(host, lobbyToken))).Name);
        Assert.Contains("ScheduledPublished", await JournalAsync(host, atlas));
    }
}
