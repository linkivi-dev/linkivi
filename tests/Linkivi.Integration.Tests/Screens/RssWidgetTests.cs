using System.Net;
using System.Net.Http.Json;
using Linkivi.Feeds;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Screens.Player;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>
/// The Flux RSS widget (applications.md, rules 17 bis and 58 to 60): offered while the application is installed, set screen by screen
/// in a band, its feed checked, its titles read by the screen without « Publier ».
/// </summary>
public class RssWidgetTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_feed_widget_set_on_a_screen_runs_the_latest_titles_of_its_feed()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (hall, token) = await PairAsync(host, owner, "Hall", zone);

        var list = await PageAsync(owner, "/settings/widgets");
        await SwitchAsync(owner, "Rss", "on");
        var saved = await SaveAsync(host, owner, horizon, hall, zone,
            Widget(true, "BandTop", ("Address", FakeFeedSource.Demo), ("Label", " Infos "), ("Count", "3"), ("Separator", "dash"), ("Time", "true"), ("Speed", "slow")));
        var window = await PageAsync(owner, $"/screens?open={hall}&tab=widgets&w=Rss");
        await PublishScreensAsync(owner);
        var device = Device(host, token);
        var widget = Assert.Single((await StateAsync(device)).Widgets!);
        var news = await device.GetFromJsonAsync<PlayerNews>(new Uri(widget.Feed!, UriKind.Relative), Ct);

        Assert.Contains("Flux RSS", list, StringComparison.Ordinal);
        Assert.Equal("/screens?done=SavedPending", saved.Headers.Location?.PathAndQuery);
        Assert.Contains("Horizon SA — Actualités · 5 articles", window, StringComparison.Ordinal);
        Assert.Contains("Nouveau site de Genève ouvert au public", window, StringComparison.Ordinal);
        Assert.Equal(("rss", "band-top", "Infos", "slow"), (widget.Kind, widget.Place, widget.Label, widget.Speed));
        Assert.Equal((3, "dash", true), (widget.Count, widget.Separator, widget.Time));
        Assert.Null(widget.Text);
        Assert.Equal("Horizon SA — Actualités", news!.Title);
    }

    [Fact]
    public async Task A_feed_widget_needs_a_feed_a_band_and_at_most_twenty_titles()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (hall, _) = await PairAsync(host, owner, "Hall", zone);
        await SwitchAsync(owner, "Rss", "on");

        var page = await TextAsync(await SaveAsync(host, owner, horizon, hall, zone, Widget(true, "BandBottom", ("Address", "https://demo.linkivi.test/page.html"))));
        var written = await TextAsync(await SaveAsync(host, owner, horizon, hall, zone, Widget(true, "BandBottom", ("Address", "ftp://demo.linkivi.test/rss"))));
        var many = await TextAsync(await SaveAsync(host, owner, horizon, hall, zone, Widget(true, "BandBottom", ("Address", FakeFeedSource.Demo), ("Count", "21"))));
        var corner = await TextAsync(await SaveAsync(host, owner, horizon, hall, zone, Widget(true, "TopLeft", ("Address", FakeFeedSource.Demo))));
        var down = await SaveAsync(host, owner, horizon, hall, zone, Widget(true, "BandBottom", ("Address", "https://news.horizon-sa.test/rss")));

        Assert.Contains("Ce lien n’est pas un flux RSS.", page, StringComparison.Ordinal);
        Assert.Contains("Adresse du flux à corriger.", written, StringComparison.Ordinal);
        Assert.Contains("De 1 à 20 titres.", many, StringComparison.Ordinal);
        Assert.Contains("Cette place ne convient pas à ce widget.", corner, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, down.StatusCode);
    }

    [Fact]
    public async Task Without_the_Flux_RSS_application_its_widget_is_hidden_and_leaves_the_screens_at_Publier()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (hall, token) = await PairAsync(host, owner, "Hall", zone);
        await SwitchAsync(owner, "Rss", "on");
        await SaveAsync(host, owner, horizon, hall, zone, Widget(true, "BandBottom", ("Address", FakeFeedSource.Demo)));
        await PublishScreensAsync(owner);
        var before = await StateAsync(Device(host, token));

        await PostAsync(owner, "/settings/apps", "apps", ("app", "rss:off"));
        var list = await PageAsync(owner, "/settings/widgets");
        var window = await PageAsync(owner, $"/screens?open={hall}&tab=widgets");
        var pending = await PageAsync(owner, "/screens");
        await PublishScreensAsync(owner);
        var gone = await StateAsync(Device(host, token));
        await PostAsync(owner, "/settings/apps?add=true&app=Rss", "install-app", ("app", "rss"));
        await PublishScreensAsync(owner);
        var back = await StateAsync(Device(host, token));

        Assert.Single(before.Widgets!);
        Assert.DoesNotContain("Flux RSS", list, StringComparison.Ordinal);
        Assert.DoesNotContain("Input.W.Rss", window, StringComparison.Ordinal);
        Assert.Contains("screen-pending", pending, StringComparison.Ordinal);
        Assert.Null(gone.Widgets);
        Assert.Equal("rss", Assert.Single(back.Widgets!).Kind);
    }

    private static Task<HttpResponseMessage> SwitchAsync(HttpClient client, string kind, string state) =>
        PostAsync(client, "/settings/widgets", "widget-switch", ("act", $"{kind}:{state}"));

    private static (string Key, string Value)[] Widget(bool on, string place, params (string Key, string Value)[] more) =>
        [("Input.W.Shown", "Rss"), .. on ? new[] { ("Input.W.Rss.On", "true") } : [], ("Input.W.Rss.Place", place),
         .. more.Select(m => ($"Input.W.Rss.{m.Key}", m.Value))];

    private static async Task<HttpResponseMessage> SaveAsync(AccountsHost host, HttpClient client, Guid organization, Guid screen, Guid zone, (string Key, string Value)[] widget)
    {
        var name = await InScreensAsync(host, organization, db => db.Screens.Where(s => s.Id == screen).Select(s => s.Name).SingleAsync(Ct));
        return await ScreenSteps.SaveAsync(client, screen, await ScreenVersionAsync(host, organization, screen), name, zone, null, widget);
    }
}
