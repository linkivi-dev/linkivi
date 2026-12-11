using System.Net;
using System.Net.Http.Json;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Screens.Player;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>
/// The Météo application (applications.md, rules 17 ter and 61 to 69): installed from the Store but not in Free, its widget set with a
/// place, the forecast given only to a screen that shows it, and uninstalled.
/// </summary>
public class WeatherWidgetTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    private const string Other = "lea@atlas.test";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Installed_from_the_store_the_weather_widget_gives_its_forecast_to_the_screen()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (hall, token) = await PairAsync(host, owner, "Hall", zone);

        var before = await PageAsync(owner, "/settings/widgets");
        using var installed = await InstallAsync(owner);
        await SwitchAsync(owner, "on");
        var missing = await TextAsync(await SaveAsync(host, owner, horizon, hall, zone, Widget(true, "BandBottom")));
        var saved = await SaveAsync(host, owner, horizon, hall, zone, Widget(true, "BandBottom", [.. Lausanne, ("Label", "Siège"), ("Show", "days"), ("Wind", "true"), ("Unit", "f")]));
        await PublishScreensAsync(owner);
        var device = Device(host, token);
        var widget = Assert.Single((await StateAsync(device)).Widgets!);
        var forecast = await device.GetFromJsonAsync<PlayerWeather>(new Uri(widget.Weather!, UriKind.Relative), Ct);
        using var elsewhere = await device.GetAsync(new Uri(PlayerEndpoints.Prefix + "/weather/47.37_8.54", UriKind.Relative), Ct);
        var places = await owner.GetStringAsync(new Uri("/weather/places?q=Gen&lang=fr", UriKind.Relative), Ct);

        Assert.DoesNotContain("Météo", before, StringComparison.Ordinal);
        Assert.Equal("/settings/apps?done=install&app=weather", installed.Headers.Location?.PathAndQuery);
        Assert.Contains("Choisissez le lieu de la météo", missing, StringComparison.Ordinal);
        Assert.Equal("/screens?done=SavedPending", saved.Headers.Location?.PathAndQuery);
        Assert.Equal(("weather", "band-bottom", "Siège"), (widget.Kind, widget.Place, widget.Label));
        Assert.Equal(("days", true, true, "f"), (widget.Show, widget.MinMax, widget.Wind, widget.Unit));
        Assert.Equal(PlayerEndpoints.Prefix + "/weather/46.52_6.63", widget.Weather);
        Assert.Null(widget.Text);
        Assert.NotEmpty(forecast!.Hours);
        Assert.Equal(5, forecast.Days.Count);
        Assert.Equal(HttpStatusCode.NotFound, elsewhere.StatusCode);
        Assert.Contains("Genève, Suisse", places, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Uninstalled_the_weather_leaves_the_screens_at_Publier_and_its_widget_goes()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (hall, token) = await PairAsync(host, owner, "Hall", zone);
        using var _ = await InstallAsync(owner);
        await SwitchAsync(owner, "on");
        await SaveAsync(host, owner, horizon, hall, zone, Widget(true, "TopRight", Lausanne));
        await PublishScreensAsync(owner);
        var before = await StateAsync(Device(host, token));

        var confirm = await PageAsync(owner, "/settings/apps?uninstall=weather");
        using var removed = await PostAsync(owner, "/settings/apps?uninstall=weather", "uninstall-app", ("app", "weather"));
        var list = await PageAsync(owner, "/settings/widgets");
        var pending = await PageAsync(owner, "/screens");
        await PublishScreensAsync(owner);
        var gone = await StateAsync(Device(host, token));

        Assert.Equal("weather", Assert.Single(before.Widgets!).Kind);
        Assert.Contains("Désinstaller « Météo » ?", confirm, StringComparison.Ordinal);
        Assert.Equal("/settings/apps?done=uninstall&app=weather", removed.Headers.Location?.PathAndQuery);
        Assert.DoesNotContain("Météo", list, StringComparison.Ordinal);
        Assert.Contains("screen-pending", pending, StringComparison.Ordinal);
        Assert.Null(gone.Widgets);
    }

    [Fact]
    public async Task Free_cannot_install_the_weather_and_another_company_never_sees_it()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync(), ("Plans:NewAccounts", "Free"));
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);

        var store = await PageAsync(owner, "/settings/apps?add=true&app=Weather");
        using var refused = await InstallAsync(owner);
        var apps = await PageAsync(owner, "/settings/apps");

        Assert.Contains("store-locked", store, StringComparison.Ordinal);
        Assert.Equal("/settings/apps?done=notinplan&app=weather", refused.Headers.Location?.PathAndQuery);
        Assert.DoesNotContain("data-app=\"weather\"", apps, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Installing_is_for_one_company_only()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        await host.VerifiedAccountAsync(Other, "Atlas");
        var owner = await host.SignedInClientAsync(Owner);
        var other = await host.SignedInClientAsync(Other);

        using var _ = await InstallAsync(owner);
        await SwitchAsync(owner, "on");
        var mine = await PageAsync(owner, "/settings/widgets");
        var theirs = await PageAsync(other, "/settings/widgets");

        Assert.Contains("Météo", mine, StringComparison.Ordinal);
        Assert.DoesNotContain("Météo", theirs, StringComparison.Ordinal);
    }

    private static readonly (string Key, string Value)[] Lausanne = [("Location", "Lausanne"), ("Region", "Vaud, Suisse"), ("Latitude", "46.5218"), ("Longitude", "6.6327")];

    private static Task<HttpResponseMessage> InstallAsync(HttpClient client) =>
        PostAsync(client, "/settings/apps?add=true&app=Weather", "install-app", ("app", "weather"));

    private static Task<HttpResponseMessage> SwitchAsync(HttpClient client, string state) =>
        PostAsync(client, "/settings/widgets", "widget-switch", ("act", $"Weather:{state}"));

    private static (string Key, string Value)[] Widget(bool on, string place, params (string Key, string Value)[] more) =>
        [("Input.W.Shown", "Weather"), .. on ? new[] { ("Input.W.Weather.On", "true") } : [], ("Input.W.Weather.Place", place),
         .. more.Select(m => ($"Input.W.Weather.{m.Key}", m.Value))];

    private static async Task<HttpResponseMessage> SaveAsync(AccountsHost host, HttpClient client, Guid organization, Guid screen, Guid zone, (string Key, string Value)[] widget)
    {
        var name = await InScreensAsync(host, organization, db => db.Screens.Where(s => s.Id == screen).Select(s => s.Name).SingleAsync(Ct));
        return await ScreenSteps.SaveAsync(client, screen, await ScreenVersionAsync(host, organization, screen), name, zone, null, widget);
    }
}
