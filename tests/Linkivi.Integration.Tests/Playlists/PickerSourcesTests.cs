using Linkivi.Integration.Tests.Accounts;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PickedSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>The tabs of the add window of Image, Vidéo and the Diaporamas (applications.md, rules 131 and 132).</summary>
public class PickerSourcesTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Without_a_source_the_window_has_no_tab()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var client = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(client, "Accueil");

        var window = await PageAsync(client, $"/playlists/{id}?add=image");

        Assert.DoesNotContain("data-picker-tab", window, StringComparison.Ordinal);
        Assert.DoesNotContain("data-sources", window, StringComparison.Ordinal);
        Assert.Contains("Importer", window, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_window_opens_on_the_first_source_while_the_library_is_empty_then_on_the_last_one_used()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, id) = await ReadyAsync(host);
        await PageAsync(client, $"/playlists/{id}?add=image&from=library");
        var empty = await PageAsync(client, $"/playlists/{id}?add=image");
        await PageAsync(client, $"/playlists/{id}?add=image&from=immich");
        var last = await PageAsync(client, $"/playlists/{id}?add=video");
        using var other = await host.SignedInClientAsync(Owner);
        var first = await PageAsync(other, $"/playlists/{id}?add=image");

        Assert.Contains("data-source-state=\"library-empty\"", empty, StringComparison.Ordinal);
        Assert.Contains("data-immich-album", last, StringComparison.Ordinal);
        Assert.Contains("value=\"canva:fake-week\"", first, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Each_tab_shows_only_what_the_application_can_play()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, _, id) = await ReadyAsync(host);
        const string Album = "&from=immich&album=00000004-0000-4000-8000-0000ffffffff";

        var images = await PageAsync(client, $"/playlists/{id}?add=slideshow-images&from=google-drive");
        var videos = await PageAsync(client, $"/playlists/{id}?add=slideshow-videos&from=google-drive");
        var designs = await PageAsync(client, $"/playlists/{id}?add=image&from=canva");
        var animated = await PageAsync(client, $"/playlists/{id}?add=video&from=canva");
        var photos = await PageAsync(client, $"/playlists/{id}?add=image{Album}");
        var films = await PageAsync(client, $"/playlists/{id}?add=video{Album}");

        Assert.Contains("google-drive:drive-front", images, StringComparison.Ordinal);
        Assert.DoesNotContain("google-drive:drive-visit", images, StringComparison.Ordinal);
        Assert.DoesNotContain("google-drive:drive-plan", images, StringComparison.Ordinal);
        Assert.Contains("google-drive:drive-visit", videos, StringComparison.Ordinal);
        Assert.DoesNotContain("google-drive:drive-front", videos, StringComparison.Ordinal);
        Assert.Contains("data-types=\"video/", videos, StringComparison.Ordinal);
        Assert.DoesNotContain("canva:fake-figures", designs, StringComparison.Ordinal);
        Assert.Contains("4 pages", designs, StringComparison.Ordinal);
        Assert.Contains("canva:fake-figures", animated, StringComparison.Ordinal);
        Assert.Contains(Photo(0), photos, StringComparison.Ordinal);
        Assert.DoesNotContain(ImmichVideo, photos, StringComparison.Ordinal);
        Assert.Contains(ImmichVideo, films, StringComparison.Ordinal);
        Assert.DoesNotContain(Photo(0), films, StringComparison.Ordinal);
    }
}
