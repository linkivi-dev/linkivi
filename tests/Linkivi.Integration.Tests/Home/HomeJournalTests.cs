using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Journal;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Home.HomeSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Home;

/// <summary>The journal written by media, lists and screens, shown on the home page and in Réglages (spec accueil.md, rules 11 to 13).</summary>
public class HomeJournalTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task Media_lists_and_screens_write_the_journal_and_close_changes_make_one_line()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);

        var media = await ImagesAsync(host, owner, horizon, "Façade", "Hall");
        await ImagesAsync(host, owner, horizon, "Parking");
        var playlist = await CreateAsync(owner, "Bienvenue");
        await AddAsync(owner, playlist, await VersionAsync(host, horizon, playlist), media);
        var other = await CreateAsync(owner, "Pause");
        await PostAsync(owner, $"/playlists/{other}?delete=true", "delete-playlist");
        var (screen, _) = await PairAsync(host, owner, "Hall du siège", zone, playlist);
        await SaveAsync(owner, screen, await ScreenVersionAsync(host, horizon, screen), "Hall", zone, playlist);
        await PublishScreensAsync(owner);
        var actions = await InAsync(host, horizon, db => db.JournalEntries.OrderBy(e => e.At).Select(e => e.Action).ToListAsync(TestContext.Current.CancellationToken));
        var home = Flat(await PageAsync(owner, "/"));
        var journal = await PageAsync(owner, "/organization/journal");

        Assert.Equal(
            [JournalAction.MediaImported, JournalAction.PlaylistCreated, JournalAction.PlaylistCreated, JournalAction.PlaylistDeleted,
             JournalAction.ScreenConnected, JournalAction.ScreensPublished],
            actions);
        Assert.Contains("Claire Martin a importé 3 médias", home, StringComparison.Ordinal);
        Assert.Contains("a créé la liste « Bienvenue »", home, StringComparison.Ordinal);
        Assert.Contains("a supprimé la liste « Pause »", home, StringComparison.Ordinal);
        Assert.Contains("a connecté l'écran « Hall du siège »", home, StringComparison.Ordinal);
        Assert.Contains("a publié l'écran « Hall »", home, StringComparison.Ordinal);
        Assert.Contains("à l'instant", home, StringComparison.Ordinal);
        Assert.Equal(3, CountOf(home, "<img src=\"/media/"));
        Assert.Contains("a créé la liste « Pause »", home, StringComparison.Ordinal);
        Assert.Contains("a importé 3 médias", journal, StringComparison.Ordinal);
        Assert.Contains("a publié l'écran « Hall »", journal, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_later_change_of_a_list_and_a_retouch_make_their_own_lines()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var media = await ImagesAsync(host, owner, horizon, "Façade");
        var playlist = await CreateAsync(owner, "Bienvenue");
        await PairAsync(host, owner, "Hall", (await ZonesAsync(host, horizon))[0]);
        await InAsync(host, horizon, db => db.JournalEntries.ExecuteUpdateAsync(
            set => set.SetProperty(e => e.At, e => e.At.AddHours(-1)), TestContext.Current.CancellationToken));

        await AddAsync(owner, playlist, await VersionAsync(host, horizon, playlist), media);
        await AddAsync(owner, playlist, await VersionAsync(host, horizon, playlist), media);
        await PostAsync(owner, $"/media?retouch={media[0]}", "retouch-media", ("Edit.Action", "save"), ("Edit.Turns", "1"));
        var home = Flat(await PageAsync(owner, "/"));
        var lines = await InAsync(host, horizon, db => db.JournalEntries.CountAsync(TestContext.Current.CancellationToken));

        Assert.Contains("a modifié la liste « Bienvenue »", home, StringComparison.Ordinal);
        Assert.Contains("a retouché « Façade »", home, StringComparison.Ordinal);
        var zurich = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich"));
        Assert.Contains(zurich.Hour == 0 ? "hier à " : "il y a 1 h", home, StringComparison.Ordinal);
        Assert.Equal(5, lines);
    }

    [Fact]
    public async Task Another_company_sees_none_of_this_activity()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("paul@atlas.test", "Atlas"));
        var paul = await host.SignedInClientAsync("paul@atlas.test");
        await PairAsync(host, paul, "Accueil", (await ZonesAsync(host, atlas))[0]);
        await ImagesAsync(host, await host.SignedInClientAsync(Owner), horizon, "Façade");

        var home = Flat(await PageAsync(paul, "/"));

        Assert.Contains("a connecté l'écran « Accueil »", home, StringComparison.Ordinal);
        Assert.DoesNotContain("Façade", home, StringComparison.Ordinal);
    }

    private static int CountOf(string text, string part) =>
        (text.Length - text.Replace(part, "", StringComparison.Ordinal).Length) / part.Length;
}
