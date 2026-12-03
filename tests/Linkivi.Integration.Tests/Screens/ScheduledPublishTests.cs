using System.Globalization;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Screens;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScheduleSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>« Programmer la publication » and the background service at the moment (spec ecrans.md, rules 20 to 27 and 29 to 30).</summary>
public class ScheduledPublishTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    [Fact]
    public async Task Programmer_takes_the_waiting_screens_and_the_service_publishes_them_at_the_moment()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var account = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, account);
        var zone = Zone((await SettingsAsync(host, account)).TimeZone);
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, _) = await PublishedPlaylistAsync(host, owner, horizon, "Noël", "Sapin");
        var (first, firstToken) = await PairAsync(host, owner, "Accueil 1", accueil, playlist);
        var (second, _) = await PairAsync(host, owner, "Accueil 2", accueil, playlist);
        var (totem, totemToken) = await PairAsync(host, owner, "Totem entrée", accueil);
        await PairAsync(host, owner, "Salle de réunion", accueil);
        await AddAsync(owner, playlist, await VersionAsync(host, horizon, playlist), await ImagesAsync(host, owner, horizon, "Neige"));
        await SaveAsync(owner, totem, await ScreenVersionAsync(host, horizon, totem), "Totem", accueil, null);
        var at = Tomorrow();

        var waiting = await PageAsync(owner, "/screens");
        var dialog = await PageAsync(owner, "/screens?schedule=new");
        var tooSoon = await TextAsync(await ScheduleAsync(owner, DateTimeOffset.UtcNow.AddMinutes(2), zone));
        var tooLate = await TextAsync(await ScheduleAsync(owner, at.AddDays(90), zone));
        var missing = await TextAsync(await PostAsync(owner, "/screens?schedule=new", "schedule-publication", ("Input.Day", ""), ("Input.Time", "08:00")));
        var scheduled = await ScheduleAsync(owner, at, zone);
        var publication = PublicationOf(scheduled);
        var page = await PageAsync(owner, scheduled.Headers.Location!.PathAndQuery);
        var home = await PageAsync(owner, "/");
        var nothingLeft = await PageAsync(owner, "/screens?schedule=new");
        var early = await RunAsync(host, at.AddMinutes(-1));
        var before = await StateAsync(Device(host, firstToken));
        var due = await RunAsync(host, at.AddSeconds(20));
        var again = await RunAsync(host, at.AddMinutes(1));
        var after = await PageAsync(owner, "/screens");

        Assert.Contains("publish-more", waiting, StringComparison.Ordinal);
        Assert.Contains("/screens?schedule=new", waiting, StringComparison.Ordinal);
        Assert.Contains("Ce qui partira · 3 écrans", dialog, StringComparison.Ordinal);
        Assert.Contains("Accueil 2", ListOf(dialog), StringComparison.Ordinal);
        Assert.Contains("<b>Totem</b><small>Renommé</small>", ListOf(dialog), StringComparison.Ordinal);
        Assert.Contains("Liste « Noël » modifiée", ListOf(dialog), StringComparison.Ordinal);
        Assert.DoesNotContain("Salle de réunion", ListOf(dialog), StringComparison.Ordinal);
        Assert.Contains("au moins 5 minutes plus tard", tooSoon, StringComparison.Ordinal);
        Assert.Contains("dans les 90 prochains jours", tooLate, StringComparison.Ordinal);
        Assert.Contains("Choisissez un jour et une heure", missing, StringComparison.Ordinal);
        Assert.Contains($"Publication programmée {TimeZoneInfo.ConvertTime(at, zone).ToString("dddd d MMMM 'à' HH:mm", French)} sur 3 écrans.", page, StringComparison.Ordinal);
        Assert.Equal(3, CountOf("screen-pending is-scheduled", page));
        Assert.Contains("schedule-bar", page, StringComparison.Ordinal);
        Assert.DoesNotContain("publish-more", page, StringComparison.Ordinal);
        Assert.Contains("seront publiés", home, StringComparison.Ordinal);
        Assert.Contains("a programmé la publication de 3 écrans", home, StringComparison.Ordinal);
        Assert.Contains("Rien à publier", nothingLeft, StringComparison.Ordinal);
        Assert.Equal(0, early);
        Assert.Single(before.Images);
        Assert.Equal(1, due);
        Assert.Equal(0, again);
        Assert.Equal(2, (await StateAsync(Device(host, firstToken))).Images.Count);
        Assert.Equal("Totem", (await StateAsync(Device(host, totemToken))).Name);
        Assert.Equal(PublicationState.Done, (await PublicationAsync(host, horizon, publication)).State);
        Assert.Null(await ScheduledForAsync(host, horizon, second));
        Assert.Null(await ScheduledForAsync(host, horizon, first));
        Assert.DoesNotContain("schedule-bar", after, StringComparison.Ordinal);
        Assert.DoesNotContain("screen-pending", after, StringComparison.Ordinal);
        Assert.Equal(["PublicationScheduled", "ScheduledPublished"], (await JournalAsync(host, horizon)).Where(a => a.Contains("Publi", StringComparison.Ordinal)).ToList());
    }

    [Fact]
    public async Task Publier_leaves_the_scheduled_screens_and_the_banner_moves_sends_or_cancels_the_publication()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var account = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, account);
        var zone = Zone((await SettingsAsync(host, account)).TimeZone);
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, _) = await PublishedPlaylistAsync(host, owner, horizon, "Noël", "Sapin");
        var (first, firstToken) = await PairAsync(host, owner, "Accueil 1", accueil, playlist);
        var (hall, hallToken) = await PairAsync(host, owner, "Hall", accueil);
        var (desk, _) = await PairAsync(host, owner, "Accueil 3", accueil);
        await AddAsync(owner, playlist, await VersionAsync(host, horizon, playlist), await ImagesAsync(host, owner, horizon, "Neige"));
        var at = Tomorrow();
        var publication = PublicationOf(await ScheduleAsync(owner, at, zone));
        await SaveAsync(owner, hall, await ScreenVersionAsync(host, horizon, hall), "Hall 2", accueil, null);
        await SaveAsync(owner, desk, await ScreenVersionAsync(host, horizon, desk), "Accueil 3", accueil, playlist);

        var published = await PublishScreensAsync(owner);
        var message = await PageAsync(owner, published.Headers.Location!.PathAndQuery);
        var moved = await MoveAsync(owner, publication, at.AddDays(1), zone);
        var movedPage = await PageAsync(owner, moved.Headers.Location!.PathAndQuery);
        var now = await PublishNowAsync(owner, publication);
        var sent = await PublicationAsync(host, horizon, publication);
        await SaveAsync(owner, hall, await ScreenVersionAsync(host, horizon, hall), "Hall 3", accueil, null);
        var second = PublicationOf(await ScheduleAsync(owner, at, zone));
        var cancelled = await CancelAsync(owner, second);
        var afterCancel = await PageAsync(owner, "/screens");

        Assert.Equal("/screens?done=Published&count=1&skipped=1", published.Headers.Location?.PathAndQuery);
        Assert.Contains("1 écran attend sa publication programmée.", message, StringComparison.Ordinal);
        Assert.Equal("Hall 2", (await StateAsync(Device(host, hallToken))).Name);
        Assert.Equal($"/screens?done=Moved&publication={publication}", moved.Headers.Location?.PathAndQuery);
        Assert.Contains("La publication programmée partira", movedPage, StringComparison.Ordinal);
        Assert.Equal("/screens?done=Published&count=1", now.Headers.Location?.PathAndQuery);
        Assert.Equal(PublicationState.Done, sent.State);
        Assert.Equal(at.AddDays(1), sent.At);
        Assert.Equal(2, (await StateAsync(Device(host, firstToken))).Images.Count);
        Assert.Null(await ScheduledForAsync(host, horizon, first));
        Assert.Equal("/screens?done=Cancelled", cancelled.Headers.Location?.PathAndQuery);
        Assert.Equal(PublicationState.Cancelled, (await PublicationAsync(host, horizon, second)).State);
        Assert.DoesNotContain("schedule-bar", afterCancel, StringComparison.Ordinal);
        Assert.Contains("publish-more", afterCancel, StringComparison.Ordinal);
        Assert.Equal(["PublicationScheduled", "ScreensPublished", "PublicationMoved", "ScreensPublished", "PublicationScheduled", "PublicationCancelled"],
            (await JournalAsync(host, horizon)).Where(a => a.Contains("Publi", StringComparison.Ordinal)).ToList());
    }

    /// <summary>The screens listed in the window.</summary>
    private static string ListOf(string page)
    {
        var list = page[page.IndexOf("sched-list", StringComparison.Ordinal)..];
        return list[..list.IndexOf("</ul>", StringComparison.Ordinal)];
    }
}
