using System.Net;
using System.Net.Http.Json;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Playlists;
using Linkivi.Screens.Player;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>
/// The Météo application in a playlist (applications.md, rules 71 to 76): offered once installed, a place chosen, the settings saved, the
/// row, what the screens receive, and the contents that leave the screens when it is uninstalled.
/// </summary>
public class PlaylistWeatherTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly (string Key, string Value)[] Lausanne = [("Location", "Lausanne"), ("Region", "Vaud, Suisse"), ("Latitude", "46.5218"), ("Longitude", "6.6327")];

    [Fact]
    public async Task Installed_the_weather_is_added_to_a_list_with_a_place_and_shown_by_the_screens()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        var path = $"/playlists/{id}?add=weather";

        var notInstalled = await PageAsync(owner, $"/playlists/{id}");
        var noWindow = await PageAsync(owner, path);
        using var _ = await InstallAsync(owner);
        var column = await PageAsync(owner, $"/playlists/{id}");
        var window = await PageAsync(owner, path);
        var missing = await TextAsync(await WeatherAsync(owner, path, await VersionAsync(host, horizon, id)));
        var refused = await ItemsAsync(host, horizon, id);
        var added = await WeatherAsync(owner, path, await VersionAsync(host, horizon, id), Lausanne);
        var item = (await ItemsAsync(host, horizon, id)).Single();
        var settings = Applications.ReadWeather(item.Application, item.Settings)!;
        var row = await PageAsync(owner, $"/playlists/{id}");
        var dialog = await PageAsync(owner, $"/playlists/{id}?content={item.Id}");
        var (_, token) = await PairAsync(host, owner, "Accueil 1", zone, id);
        await PublishScreensAsync(owner);
        var device = Device(host, token);
        var shown = Assert.Single((await StateAsync(device)).Images);
        var forecast = await device.GetFromJsonAsync<PlayerWeather>(new Uri(shown.Weather!.Url, UriKind.Relative), Ct);
        using var elsewhere = await device.GetAsync(new Uri(PlayerEndpoints.Prefix + "/weather/47.37_8.54", UriKind.Relative), Ct);

        Assert.DoesNotContain("data-app=\"weather\"", notInstalled, StringComparison.Ordinal);
        Assert.DoesNotContain("data-weather-preview", noWindow, StringComparison.Ordinal);
        Assert.Contains("data-app=\"weather\"", column, StringComparison.Ordinal);
        Assert.Contains("Nouvelle météo", window, StringComparison.Ordinal);
        Assert.Contains("data-weather-preview", window, StringComparison.Ordinal);
        Assert.Contains("Choisissez un lieu.", missing, StringComparison.Ordinal);
        Assert.Empty(refused);
        Assert.Equal($"/playlists/{id}?done=Added", added.Headers.Location?.PathAndQuery);
        Assert.Equal((Applications.Weather, 15), (item.Application, item.DurationSeconds));
        Assert.Equal(("Météo · Lausanne", "Lausanne", "Vaud, Suisse", 46.5218, 6.6327), (settings.Name, settings.Location, settings.Region, settings.Latitude, settings.Longitude));
        Assert.Contains("Météo · Lausanne", row, StringComparison.Ordinal);
        Assert.Contains("Aujourd’hui et 4 jours", row, StringComparison.Ordinal);
        Assert.Contains("Retirer de la liste", dialog, StringComparison.Ordinal);
        Assert.Contains("Vaud, Suisse", dialog, StringComparison.Ordinal);
        Assert.Equal(15, shown.DurationSeconds);
        Assert.Equal((PlayerEndpoints.Prefix + "/weather/46.52_6.63", "Lausanne", "days", true, true, false, true, "c", "dark"),
            (shown.Weather.Url, shown.Weather.Place, shown.Weather.Presentation, shown.Weather.Wind, shown.Weather.Rain, shown.Weather.Humidity, shown.Weather.Time, shown.Weather.Unit, shown.Weather.Look));
        Assert.NotEmpty(forecast!.Hours);
        Assert.Contains(forecast.Hours, h => h.Humidity > 0);
        Assert.Equal(HttpStatusCode.NotFound, elsewhere.StatusCode);
    }

    [Fact]
    public async Task Settings_are_saved_shown_under_the_name_and_given_to_the_screens()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        using var _ = await InstallAsync(owner);
        await WeatherAsync(owner, $"/playlists/{id}?add=weather", await VersionAsync(host, horizon, id), Lausanne);
        var content = (await ItemsAsync(host, horizon, id)).Single();

        var saved = await WeatherAsync(owner, $"/playlists/{id}?content={content.Id}", await VersionAsync(host, horizon, id),
            [.. Lausanne, ("Name", "Météo du siège"), ("Duration", "0:30"), ("Presentation", "today"), ("Wind", ""), ("Rain", ""), ("Humidity", "on"), ("Time", ""), ("Unit", "f"),
             ("Look", "light"), ("Period", "on"), ("From", "1.12.2026"), ("To", "31.12.2026")]);
        var item = (await ItemsAsync(host, horizon, id)).Single();
        var settings = Applications.ReadWeather(item.Application, item.Settings)!;
        var row = await PageAsync(owner, $"/playlists/{id}");

        Assert.Equal($"/playlists/{id}?done=Saved", saved.Headers.Location?.PathAndQuery);
        Assert.Equal(30, item.DurationSeconds);
        Assert.Equal(("Météo du siège", WeatherSettings.Today, false, false, true, false), (settings.Name, settings.Presentation, settings.ShowWind, settings.ShowRain, settings.ShowHumidity, settings.ShowTime));
        Assert.Equal((WeatherSettings.Fahrenheit, "light", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)), (settings.Unit, settings.Look, settings.From, settings.To));
        foreach (var word in new[] { "Météo du siège", "Aujourd’hui", "°F", "Clair", "1.12.2026 – 31.12.2026" })
        {
            Assert.Contains(word, row, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Uninstalled_the_weather_contents_leave_the_screens_at_Publier()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        using var _ = await InstallAsync(owner);
        await WeatherAsync(owner, $"/playlists/{id}?add=weather", await VersionAsync(host, horizon, id), Lausanne);
        var (_, token) = await PairAsync(host, owner, "Accueil 1", zone, id);
        await PublishScreensAsync(owner);
        var device = Device(host, token);
        var before = Assert.Single((await StateAsync(device)).Images);

        using var removed = await PostAsync(owner, "/settings/apps?uninstall=weather", "uninstall-app", ("app", "weather"));
        var pending = await PageAsync(owner, "/screens");
        var kept = await ItemsAsync(host, horizon, id);
        await PublishScreensAsync(owner);
        var after = await StateAsync(device);
        using var forecast = await device.GetAsync(new Uri(before.Weather!.Url, UriKind.Relative), Ct);

        Assert.Contains("screen-pending", pending, StringComparison.Ordinal);
        Assert.Single(kept);
        Assert.Empty(after.Images);
        Assert.Equal(HttpStatusCode.NotFound, forecast.StatusCode);
    }

    private static Task<HttpResponseMessage> InstallAsync(HttpClient client) =>
        PostAsync(client, "/settings/apps?add=true&app=Weather", "install-app", ("app", "weather"));

    /// <summary>« Ajouter à la liste » or « Enregistrer » in the window of a Météo content; the checkboxes the mockup ticks unless given.</summary>
    private static Task<HttpResponseMessage> WeatherAsync(HttpClient client, string path, string version, params (string Key, string Value)[] fields)
    {
        var all = new List<(string, string)> { ("Input.Version", version), ("act", "save") };
        foreach (var (key, value) in new[] { ("Duration", "0:15"), ("Presentation", "days"), ("Wind", "on"), ("Rain", "on"), ("Time", "on"), ("Unit", "c"), ("Look", "dark") })
        {
            if (!fields.Any(f => f.Key == key))
            {
                all.Add((key, value));
            }
        }

        return PostAsync(client, path, "weather-settings", [.. all, .. fields.Where(f => f.Value.Length > 0)]);
    }
}
