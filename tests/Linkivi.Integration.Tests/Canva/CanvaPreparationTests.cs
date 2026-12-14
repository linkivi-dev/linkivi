using System.Net;
using Linkivi.Canva;
using static Linkivi.Integration.Tests.Canva.CanvaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Canva;

/// <summary>
/// Waiting for a design to be ready (applications.md, rule 102; ecrans.md, rule 20), with the fake Canva holding the export: the window
/// « Préparation », the band of the list, « Publier » that warns first and publishes without the design on « Publier sans lui ».
/// </summary>
public class CanvaPreparationTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task A_design_in_preparation_is_followed_in_its_window_and_Publier_warns_before_leaving_it_out()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);
        var (_, token) = await PairAsync(host, owner, "Accueil 1", zone, id);
        await PublishScreensAsync(owner);
        host.Service<FakeCanvaDesigns>().Holds = true;

        using var added = await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-week", mode: "animated");
        var content = Assert.Single(await ItemsAsync(host, horizon, id)).Id;
        var preparing = await PageAsync(owner, $"/playlists/{id}?prepare={content}");
        var list = await PageAsync(owner, $"/playlists/{id}");
        var warned = await TextAsync(await PublishScreensAsync(owner));
        var notSent = await StateAsync(Device(host, token));
        using var without = await PostAsync(owner, "/screens", "publish-screens", ("Without", "true"));
        host.Service<FakeCanvaDesigns>().Holds = false;
        await FinishedAsync(host, horizon);
        var ready = await PageAsync(owner, $"/playlists/{id}?prepare={content}");
        using var published = await PublishScreensAsync(owner);
        var sent = await StateAsync(Device(host, token));

        Assert.Equal($"/playlists/{id}?prepare={content}", added.Headers.Location?.PathAndQuery);
        Assert.Contains("Préparation de « Accueil — semaine 50 »", preparing, StringComparison.Ordinal);
        Assert.Contains("Canva crée la vidéo", preparing, StringComparison.Ordinal);
        Assert.Contains("Continuer en arrière-plan", preparing, StringComparison.Ordinal);
        Assert.Contains("data-canva-prepare=", preparing, StringComparison.Ordinal);
        Assert.Contains("1 contenu en préparation.", list, StringComparison.Ordinal);
        Assert.Contains("data-canva-waiting", list, StringComparison.Ordinal);
        Assert.Contains("Un design Canva n’est pas encore prêt", warned, StringComparison.Ordinal);
        Assert.Contains("« Accueil — semaine 50 » (liste « Bienvenue ») est encore en préparation.", warned, StringComparison.Ordinal);
        Assert.Contains("Publier sans lui", warned, StringComparison.Ordinal);
        Assert.Empty(notSent.Images);
        Assert.Equal(HttpStatusCode.Redirect, without.StatusCode);
        Assert.Contains("done=Published", without.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Contains("« Accueil — semaine 50 » est prêt", ready, StringComparison.Ordinal);
        Assert.Contains("data-canva-ready", ready, StringComparison.Ordinal);
        Assert.Contains("Ouvrir le contenu", ready, StringComparison.Ordinal);
        Assert.Contains("done=Published", published.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.True(Assert.Single(sent.Images).Video);
    }
}
