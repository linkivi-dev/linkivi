using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>A screen, its device and its token stay within their organization (CLAUDE.md, « Multi-client »).</summary>
public class ScreenIsolationTests(PostgresFixture postgres)
{
    private const string Claire = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";

    [Fact]
    public async Task Another_organization_neither_sees_the_screen_nor_lends_it_its_playlists_or_images()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Claire, "Horizon SA"));
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Paul, "Atlas"));
        var claire = await host.SignedInClientAsync(Claire);
        var paul = await host.SignedInClientAsync(Paul);
        var (atlasPlaylist, atlasImages) = await PublishedPlaylistAsync(host, paul, atlas, "Atlas", "Logo Atlas");
        var (screen, token) = await PairAsync(host, claire, "Accueil 1", (await ZonesAsync(host, horizon))[0]);
        var device = Device(host, token);

        var atlasPage = await PageAsync(paul, "/screens");
        var atlasWindow = await PageAsync(paul, $"/screens?open={screen}");
        var borrowed = await TextAsync(await SaveAsync(claire, screen, await ScreenVersionAsync(host, horizon, screen), "Accueil 1", (await ZonesAsync(host, horizon))[0], atlasPlaylist));
        var image = await device.GetAsync(new Uri($"/api/player/v1/media/{atlasImages[0]}", UriKind.Relative), TestContext.Current.CancellationToken);
        var atlasZone = await TextAsync(await ConnectAsync(claire, (await RequestCodeAsync(host)).Code, "Accueil 2", (await ZonesAsync(host, atlas))[0]));

        Assert.DoesNotContain("Accueil 1", atlasPage, StringComparison.Ordinal);
        Assert.Contains("Cet écran n'existe plus.", atlasWindow, StringComparison.Ordinal);
        Assert.Contains("Cette liste ne peut plus être choisie.", borrowed, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, image.StatusCode);
        Assert.Contains("Choisissez une de vos zones.", atlasZone, StringComparison.Ordinal);
        Assert.Empty(await InScreensAsync(host, atlas, db => db.Screens.ToListAsync(TestContext.Current.CancellationToken)));
        Assert.Empty(await InScreensAsync(host, atlas, db => db.Contacts.ToListAsync(TestContext.Current.CancellationToken)));
    }
}
