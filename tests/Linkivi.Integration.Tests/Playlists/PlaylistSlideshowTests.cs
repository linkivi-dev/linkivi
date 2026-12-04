using Linkivi.Integration.Tests.Accounts;
using Linkivi.Media.Contracts;
using Linkivi.Modularity;
using Linkivi.Playlists;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>
/// The Diaporama images and Diaporama vidéos applications (applications.md, rules 33 to 43): several media chosen in the order of the clicks,
/// the settings common to all, the length they give, and what the screens receive.
/// </summary>
public class PlaylistSlideshowTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task P_images_chosen_in_order_become_one_slideshow_set_then_shown_by_the_screens()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var media = await ImagesAsync(host, owner, horizon, "Hall", "Façade", "Salle");
        var id = await CreateAsync(owner, "Bienvenue");

        var window = await PageAsync(owner, $"/playlists/{id}?add=slideshow-images");
        var added = await PostAsync(owner, $"/playlists/{id}?add=slideshow-images", "add-images", ("Input.Version", await VersionAsync(host, horizon, id)),
            ("MediaId", media[2].ToString()), ("MediaId", media[0].ToString()), ("MediaId", media[1].ToString()));
        var content = (await ItemsAsync(host, horizon, id)).Single();
        var dialog = await PageAsync(owner, $"/playlists/{id}?content={content.Id}");
        var saved = await SlideshowAsync(owner, id, content.Id, await VersionAsync(host, horizon, id), [media[1], media[2]],
            ("Seconds", "5"), ("Order", "random"), ("Transition", "slide"), ("Motion", "alternate"), ("Name", "Accueil"));
        var timed = (await ItemsAsync(host, horizon, id)).Single();
        var row = await PageAsync(owner, $"/playlists/{id}");
        await PublishAsync(host, horizon, id);
        var (_, token) = await PairAsync(host, owner, "Accueil 1", zone, id);
        var state = await StateAsync(Device(host, token));

        Assert.Contains("name=\"MediaId\"", window, StringComparison.Ordinal);
        Assert.Contains("type=\"checkbox\"", window, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{id}?done=Added", added.Headers.Location?.PathAndQuery);
        Assert.Equal(("slideshow-images", 30), (content.Application, content.DurationSeconds));
        Assert.Equal([media[2], media[0], media[1]], Applications.ReadSlideshow(content.Application, content.Settings)!.Media.Select(m => m.MediaId));
        Assert.Contains("name=\"Media\"", dialog, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{id}?done=Saved", saved.Headers.Location?.PathAndQuery);
        Assert.Equal(10, timed.DurationSeconds);
        Assert.Contains("Accueil", row, StringComparison.Ordinal);
        Assert.Contains("2 images", row, StringComparison.Ordinal);
        Assert.Contains("Au hasard", row, StringComparison.Ordinal);
        Assert.Equal(2, state.Images.Count);
        Assert.All(state.Images, image => Assert.Equal((5, "slide"), (image.DurationSeconds, image.Transition)));
        Assert.Equal([$"/api/player/v1/media/{media[1]}", $"/api/player/v1/media/{media[2]}"], state.Images.Select(i => i.Url));
        Assert.Equal(["zoom-in", "zoom-out"], state.Images.Select(i => i.Motion));
        Assert.Single(state.Images.Select(i => i.Shuffle).Distinct());
        Assert.NotNull(state.Images[0].Shuffle);
    }

    [Fact]
    public async Task A_slideshow_without_media_or_longer_than_an_hour_is_refused_and_nothing_is_saved()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var media = await ImagesAsync(host, owner, horizon, "Hall", "Façade");
        var id = await CreateAsync(owner, "Bienvenue");
        await PostAsync(owner, $"/playlists/{id}?add=slideshow-images", "add-images", ("Input.Version", await VersionAsync(host, horizon, id)),
            ("MediaId", media[0].ToString()), ("MediaId", media[1].ToString()));
        var content = (await ItemsAsync(host, horizon, id)).Single();

        var empty = await TextAsync(await SlideshowAsync(owner, id, content.Id, await VersionAsync(host, horizon, id), [], ("Seconds", "5")));
        var tooLong = await TextAsync(await SlideshowAsync(owner, id, content.Id, await VersionAsync(host, horizon, id), media, ("Seconds", "31:00")));
        var invalid = await TextAsync(await SlideshowAsync(owner, id, content.Id, await VersionAsync(host, horizon, id), media, ("Seconds", "0")));

        Assert.Contains("Gardez au moins un média.", empty, StringComparison.Ordinal);
        Assert.Contains("Le diaporama dure plus de 60 minutes.", tooLong, StringComparison.Ordinal);
        Assert.Contains("name=\"Seconds\"", invalid, StringComparison.Ordinal);
        Assert.Equal(20, (await ItemsAsync(host, horizon, id)).Single().DurationSeconds);
    }

    [Fact]
    public async Task More_media_join_a_slideshow_at_its_end_without_doubles()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var media = await ImagesAsync(host, owner, horizon, "Hall", "Façade", "Salle");
        var id = await CreateAsync(owner, "Bienvenue");
        await PostAsync(owner, $"/playlists/{id}?add=slideshow-images", "add-images", ("Input.Version", await VersionAsync(host, horizon, id)), ("MediaId", media[0].ToString()));
        var content = (await ItemsAsync(host, horizon, id)).Single();

        var window = await PageAsync(owner, $"/playlists/{id}?content={content.Id}&append=true");
        var added = await PostAsync(owner, $"/playlists/{id}?content={content.Id}&append=true", "add-images", ("Input.Version", await VersionAsync(host, horizon, id)),
            ("MediaId", media[0].ToString()), ("MediaId", media[2].ToString()), ("MediaId", media[1].ToString()));
        var item = (await ItemsAsync(host, horizon, id)).Single();

        Assert.Contains("Ajouter au diaporama", window, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{id}?content={content.Id}", added.Headers.Location?.PathAndQuery);
        Assert.Equal([media[0], media[2], media[1]], Applications.ReadSlideshow(item.Application, item.Settings)!.Media.Select(m => m.MediaId));
        Assert.Equal(30, item.DurationSeconds);
    }

    [Fact]
    public async Task P_videos_keep_their_own_extract_and_the_slideshow_lasts_their_sum()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        await ImportAsync(owner, ("Visite.mp4", FakeVideo("duration=42.3")), ("Hall.mp4", FakeVideo("duration=12")), ("Façade.png", Png(64, 40)));
        var ids = await InMediaAsync(host, horizon, db => db.Items.ToDictionaryAsync(i => i.Name, i => i.Id, TestContext.Current.CancellationToken));
        await ConvertedAsync(host, horizon, ids["Visite"]);
        await ConvertedAsync(host, horizon, ids["Hall"]);
        var id = await CreateAsync(owner, "Bienvenue");

        var window = await PageAsync(owner, $"/playlists/{id}?add=slideshow-videos");
        await PostAsync(owner, $"/playlists/{id}?add=slideshow-videos", "add-images", ("Input.Version", await VersionAsync(host, horizon, id)),
            ("MediaId", ids["Visite"].ToString()), ("MediaId", ids["Hall"].ToString()), ("MediaId", ids["Façade"].ToString()));
        var content = (await ItemsAsync(host, horizon, id)).Single();
        var bad = await TextAsync(await SlideshowAsync(owner, id, content.Id, await VersionAsync(host, horizon, id), [ids["Visite"], ids["Hall"]],
            (Key("Start", ids["Visite"]), "0:00"), (Key("End", ids["Visite"]), "0:50"), (Key("Start", ids["Hall"]), "0:00"), (Key("End", ids["Hall"]), "0:12")));
        var saved = await SlideshowAsync(owner, id, content.Id, await VersionAsync(host, horizon, id), [ids["Visite"], ids["Hall"]],
            (Key("Start", ids["Visite"]), "0:05"), (Key("End", ids["Visite"]), "0:20"), (Key("Start", ids["Hall"]), "0:00"), (Key("End", ids["Hall"]), "0:12"),
            ("Transition", "fade-black"), ("Sound", "on"), ("Volume", "40"));
        var timed = (await ItemsAsync(host, horizon, id)).Single();
        await PublishAsync(host, horizon, id);
        var (_, token) = await PairAsync(host, owner, "Accueil 1", zone, id);
        var state = await StateAsync(Device(host, token));

        Assert.Contains("Visite", window, StringComparison.Ordinal);
        Assert.DoesNotContain("Façade", window, StringComparison.Ordinal);
        Assert.Equal(("slideshow-videos", 55), (content.Application, content.DurationSeconds));
        Assert.Contains("Un extrait est vide ou dépasse la fin de sa vidéo.", bad, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{id}?done=Saved", saved.Headers.Location?.PathAndQuery);
        Assert.Equal(27, timed.DurationSeconds);
        Assert.Equal([(5, (int?)20, 15), (0, null, 12)], state.Images.Select(i => (i.Start, i.End, i.DurationSeconds)));
        Assert.All(state.Images, image => Assert.Equal((true, 40, "fade-black"), (image.Video, image.Volume, image.Transition)));
    }

    [Fact]
    public async Task A_media_of_a_slideshow_counts_as_used_and_is_replaced_in_it()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var media = await ImagesAsync(host, owner, horizon, "Hall", "Façade", "Salle");
        var id = await CreateAsync(owner, "Bienvenue");
        await PostAsync(owner, $"/playlists/{id}?add=slideshow-images", "add-images", ("Input.Version", await VersionAsync(host, horizon, id)),
            ("MediaId", media[0].ToString()), ("MediaId", media[1].ToString()));

        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(horizon);
        var usages = scope.ServiceProvider.GetServices<IMediaUsage>().ToList();
        var usedBy = new List<string>();
        var other = new List<string>();
        foreach (var usage in usages)
        {
            usedBy.AddRange(await usage.UsedByAsync(media[1], TestContext.Current.CancellationToken));
            other.AddRange(await usage.UsedByAsync(media[2], TestContext.Current.CancellationToken));
        }

        foreach (var usage in usages)
        {
            await usage.ReplaceAsync(media[1], media[2], TestContext.Current.CancellationToken);
        }

        var item = (await ItemsAsync(host, horizon, id)).Single();

        Assert.Equal(["Bienvenue"], usedBy);
        Assert.Empty(other);
        Assert.Equal([media[0], media[2]], Applications.ReadSlideshow(item.Application, item.Settings)!.Media.Select(m => m.MediaId));
    }

    private static string Key(string field, Guid media) => $"{field}.{media}";

    /// <summary>« Enregistrer » in the window of a slideshow: these media in this order, with these fields.</summary>
    private static Task<HttpResponseMessage> SlideshowAsync(HttpClient client, Guid playlist, Guid content, string version, IReadOnlyList<Guid> media, params (string Key, string Value)[] fields) =>
        SettingsAsync(client, playlist, content, version, [.. media.Select(m => ("Media", m.ToString())), .. fields]);
}
