using Linkivi.Google;
using Linkivi.Google.Contracts;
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
