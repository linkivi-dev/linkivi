using Linkivi.Integration.Tests.Accounts;
using Linkivi.Screens.Player;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>Landscape or portrait, the cards of the Screens page and the previews (spec ecrans.md, rules 8, 15, 16; players.md, rules 15 to 17; listes.md, rule 16).</summary>
public class ScreenShapeTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task A_portrait_screen_reaches_its_device_turned_the_chosen_way_once_published()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, images) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "Façade");
        var (screen, token) = await PairAsync(host, owner, "Hall", zone, playlist);
        var device = Device(host, token);
        var landscape = await StateAsync(device);
        using var stream = await device.GetAsync(new Uri("/api/player/v1/events", UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);
        using var reader = new StreamReader(await stream.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken));
        await EventAsync(reader);

        var saved = await SaveAsync(owner, screen, await ScreenVersionAsync(host, horizon, screen), "Hall", zone, playlist,
            ("Input.Orientation", "Portrait"), ("Input.Rotation", "CounterClockwise"));
        var waiting = await StateAsync(device);
        await PublishScreensAsync(owner);
        var announced = await EventAsync(reader);
        var portrait = await StateAsync(device);
        var cards = await PageAsync(owner, "/screens");
        var window = await PageAsync(owner, $"/screens?open={screen}");
        await SaveAsync(owner, screen, await ScreenVersionAsync(host, horizon, screen), "Hall", zone, playlist, ("Input.Orientation", "Landscape"));
        await PublishScreensAsync(owner);
        var back = await StateAsync(device);
        var reopened = await PageAsync(owner, $"/screens?open={screen}");

        Assert.Equal((PlayerState.Landscape, 0), (landscape.Orientation, landscape.Rotation));
        Assert.Equal("/screens?done=SavedPending", saved.Headers.Location?.PathAndQuery);
        Assert.Equal(landscape.Revision, waiting.Revision);
        Assert.Equal((PlayerState.Portrait, 270), (portrait.Orientation, portrait.Rotation));
        Assert.Equal(portrait.Revision, announced);
        Assert.NotEqual(landscape.Revision, portrait.Revision);
        Assert.Contains("screen-card is-portrait", cards, StringComparison.Ordinal);
        Assert.Contains($"src=\"/media/{images[0]}/thumbnail\"", cards, StringComparison.Ordinal);
        Assert.Contains("value=\"Portrait\" checked", window, StringComparison.Ordinal);
        Assert.Contains("value=\"CounterClockwise\" checked", window, StringComparison.Ordinal);
        Assert.Equal((PlayerState.Landscape, 0, landscape.Revision), (back.Orientation, back.Rotation, back.Revision));
        Assert.Contains("value=\"CounterClockwise\" checked", reopened, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_format_the_window_does_not_know_changes_nothing()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (screen, token) = await PairAsync(host, owner, "Hall", zone);

        var saved = await SaveAsync(owner, screen, await ScreenVersionAsync(host, horizon, screen), "Hall", zone, null,
            ("Input.Orientation", "1"), ("Input.Rotation", "Sideways"));
        var state = await StateAsync(Device(host, token));

        Assert.Equal("/screens?done=Saved", saved.Headers.Location?.PathAndQuery);
        Assert.Equal((PlayerState.Landscape, 0), (state.Orientation, state.Rotation));
    }

    [Fact]
    public async Task The_search_keeps_the_screens_whose_name_holds_the_words()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        await PairAsync(host, owner, "Accueil 1", zone);
        await PairAsync(host, owner, "Hall, colonne", zone);

        var found = await PageAsync(owner, "/screens?q=hall");
        var none = await PageAsync(owner, "/screens?q=atelier");

        Assert.Contains("aria-label=\"Hall, colonne\"", found, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-label=\"Accueil 1\"", found, StringComparison.Ordinal);
        Assert.Contains("1 écran", found, StringComparison.Ordinal);
        Assert.Contains("Aucun écran ne correspond à « atelier ».", none, StringComparison.Ordinal);
        Assert.Contains("value=\"atelier\"", none, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_content_is_previewed_at_the_format_of_the_screens_of_its_playlist()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "Façade");
        var content = (await ItemsAsync(host, horizon, playlist))[0].Id;
        var window = $"/playlists/{playlist}?content={content}";
        var nowhere = await PageAsync(owner, window);
        var (hall, _) = await PairAsync(host, owner, "Hall", zone, playlist);
        await SaveAsync(owner, hall, await ScreenVersionAsync(host, horizon, hall), "Hall", zone, playlist, ("Input.Orientation", "Portrait"));
        await PublishScreensAsync(owner);
        var portrait = await PageAsync(owner, window);
        await PairAsync(host, owner, "Accueil", zone, playlist);
        var both = await PageAsync(owner, window);

        Assert.DoesNotContain("is-portrait", nowhere, StringComparison.Ordinal);
        Assert.DoesNotContain("preview-format", nowhere, StringComparison.Ordinal);
        Assert.Contains("preview-stage look-stage is-portrait", portrait, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"preview-format\"", portrait, StringComparison.Ordinal);
        Assert.Contains("name=\"preview-format\" value=\"landscape\" checked", both, StringComparison.Ordinal);
        Assert.Contains("name=\"preview-format\" value=\"portrait\"", both, StringComparison.Ordinal);
    }

    private static async Task<string> EventAsync(StreamReader reader)
    {
        while (await reader.ReadLineAsync(TestContext.Current.CancellationToken) is { } line)
        {
            if (line.StartsWith("data: ", StringComparison.Ordinal))
            {
                return line["data: ".Length..];
            }
        }

        throw new InvalidOperationException("The event stream ended.");
    }
}
