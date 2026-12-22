using Linkivi.Google;
using Linkivi.Google.Contracts;
using Linkivi.Playlists;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Google.GoogleSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Google;

/// <summary>
/// « Mise à jour automatique » (applications.md, rules 124 and 125), with the fake Google: a presentation changed in Google is copied again on
/// its own and its list waits for « Publier »; the owner turns it off for the whole company in Réglages › Applications.
/// </summary>
public class GoogleFollowTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task A_presentation_changed_in_Google_is_copied_again_on_its_own_and_the_list_waits_for_publish()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list) = await PlacedAsync(host);
        await PublishAsync(host, horizon, list);
        await FollowAsync(host, horizon);
        var quiet = (await FinishedAsync(host, horizon)).Count;

        host.Service<FakeGoogleFiles>().Change("fake-home", FakeGoogleFiles.Changed.AddDays(3));
        await FollowAsync(host, horizon);
        var copies = await FinishedAsync(host, horizon);
        var (content, settings) = await ContentAsync(host, horizon, list);
        var playlist = await PlaylistAsync(host, horizon, list);
        var window = await PageAsync(owner, $"/playlists/{list}?content={content}");
        await FollowAsync(host, horizon);

        Assert.Equal(1, quiet);
        Assert.Equal(2, copies.Count);
        Assert.Equal((null, true, FakeGoogleFiles.Changed.AddDays(3)), (settings.UpdateId, settings.AutoUpdated, settings.FileUpdatedAt));
        Assert.NotEqual(playlist.PublishedRevision, playlist.DraftRevision);
        Assert.Contains("Mise à jour automatiquement le ", window, StringComparison.Ordinal);
        Assert.Equal(2, (await FinishedAsync(host, horizon)).Count);
    }

    [Fact]
    public async Task Turned_off_a_changed_presentation_waits_for_update_from_Google()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list) = await PlacedAsync(host);
        using var off = await PostAsync(owner, "/settings/apps", "apps", ("google-auto", "off"));
        host.Service<FakeGoogleFiles>().Change("fake-home", FakeGoogleFiles.Changed.AddDays(3));

        var followed = await FollowAsync(host, horizon);
        var page = await PageAsync(owner, $"/playlists/{list}");
        var (content, _) = await ContentAsync(host, horizon, list);
        using var update = await WindowAsync(owner, list, content, await VersionAsync(host, horizon, list), ("act", "update"), ("Pages", "all"), ("Seconds", "0:10"));
        var copies = await FinishedAsync(host, horizon);
        var after = await PageAsync(owner, $"/playlists/{list}");

        Assert.Contains("data-google-auto=\"off\"", await PageAsync(owner, "/settings/apps"), StringComparison.Ordinal);
        Assert.Equal(0, followed);
        Assert.Contains("Modifiée dans Google", page, StringComparison.Ordinal);
        Assert.Equal(2, copies.Count);
        Assert.DoesNotContain("Modifiée dans Google", after, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_presentation_deleted_in_Google_keeps_playing_and_the_list_says_so()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list) = await PlacedAsync(host);
        host.Service<FakeGoogleFiles>().Delete("fake-home");

        await FollowAsync(host, horizon);
        var page = await PageAsync(owner, $"/playlists/{list}");
        var (content, settings) = await ContentAsync(host, horizon, list);
        var window = await PageAsync(owner, $"/playlists/{list}?content={content}");
        var add = await PageAsync(owner, $"/playlists/{list}?add=google-slides");

        Assert.Equal(6, settings.Pages.Count);
        Assert.Contains("Supprimée de Google Drive", page, StringComparison.Ordinal);
        Assert.Contains("La dernière version reprise continue de passer.", window, StringComparison.Ordinal);
        Assert.DoesNotContain("data-google-update", window, StringComparison.Ordinal);
        Assert.Contains("Aucune présentation choisie", add, StringComparison.Ordinal);
        Assert.All(await FinishedAsync(host, horizon), c => Assert.Equal(GoogleCopyState.Done, c.State));
    }

    [Fact]
    public async Task A_slide_chosen_stays_chosen_when_another_leaves_the_presentation()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list) = await PlacedAsync(host);
        var (content, _) = await ContentAsync(host, horizon, list);
        using var saved = await WindowAsync(owner, list, content, await VersionAsync(host, horizon, list), ("Pages", "some"), ("Page", "1"), ("Page", "3"), ("Seconds", "0:10"));
        host.Service<FakeGoogleFiles>().RemoveFirstSlide("fake-home", FakeGoogleFiles.Changed.AddDays(3));

        await FollowAsync(host, horizon);
        await FinishedAsync(host, horizon);
        var (_, settings) = await ContentAsync(host, horizon, list);

        Assert.Equal((5, 10), (settings.Pages.Count, settings.TotalSeconds));
        Assert.Equal([2], settings.Chosen);
        Assert.Equal([4], settings.Skipped);
    }

    [Fact]
    public async Task Google_down_during_an_update_leaves_no_slide_behind_and_is_tried_again_half_an_hour_later()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (_, horizon, list) = await PlacedAsync(host);
        var files = host.Service<FakeGoogleFiles>();
        files.Change("fake-home", FakeGoogleFiles.Changed.AddDays(3));
        files.DownAtSlide = 3;

        await FollowAsync(host, horizon);
        var failed = (await FinishedAsync(host, horizon))[^1];
        files.DownAtSlide = null;
        await FollowAsync(host, horizon);
        var soon = (await FinishedAsync(host, horizon)).Count;
        await InGoogleAsync(host, horizon, db => db.Copies.ExecuteUpdateAsync(s => s.SetProperty(c => c.RequestedAt, c => c.RequestedAt.AddMinutes(-31)), TestContext.Current.CancellationToken));
        await FollowAsync(host, horizon);
        var copies = await FinishedAsync(host, horizon);
        var (_, settings) = await ContentAsync(host, horizon, list);

        Assert.Equal((GoogleCopyState.Failed, GoogleCopyProblem.Down, 0), (failed.State, failed.Problem, failed.Slides.Count));
        Assert.Equal((2, 3), (soon, copies.Count));
        Assert.Equal((null, FakeGoogleFiles.Changed.AddDays(3)), (settings.UpdateId, settings.FileUpdatedAt));
    }

    [Fact]
    public async Task A_new_version_over_60_minutes_does_not_take_the_place_of_the_one_playing()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list) = await PlacedAsync(host);
        var (content, before) = await ContentAsync(host, horizon, list);
        await InPlaylistsAsync(host, horizon, async db =>
        {
            var item = await db.Items.SingleAsync(TestContext.Current.CancellationToken);
            item.Settings = Applications.Write(before with { SecondsPerPage = 3000 });
            return await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
        host.Service<FakeGoogleFiles>().Change("fake-home", FakeGoogleFiles.Changed.AddDays(3));

        await FollowAsync(host, horizon);
        await FinishedAsync(host, horizon);
        var (_, settings) = await ContentAsync(host, horizon, list);

        Assert.Equal(before.Pages, settings.Pages);
        Assert.Contains("Dure plus de 60 minutes", await PageAsync(owner, $"/playlists/{list}"), StringComparison.Ordinal);
        Assert.Contains("La version d’avant continue de passer.", await PageAsync(owner, $"/playlists/{list}?content={content}"), StringComparison.Ordinal);
    }

    private static async Task<(HttpClient Owner, Guid Horizon, Guid List)> PlacedAsync(Accounts.AccountsHost host)
    {
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var list = await CreateAsync(owner, "Accueil");
        await ReadyAsync(owner, list, "fake-home");
        using var _ = await AddAsync(owner, list, await VersionAsync(host, horizon, list), "fake-home");
        await FinishedAsync(host, horizon);
        return (owner, horizon, list);
    }
}
