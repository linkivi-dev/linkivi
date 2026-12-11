using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Screens.Player;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.CompositionSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>
/// The Météo element of a composition (compositions.md, rule 11 quater; applications.md, rule 17 bis): offered while Météo is installed,
/// its place and settings kept, its forecast given to the screens that show it, gone with its application.
/// </summary>
public class CompositionWeatherTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private const string WeatherPage = """
        {"v":1,"w":1920,"h":1080,"bg":"#0B1F3A","els":[
          {"id":"e1","type":"text","x":115,"y":350,"w":700,"h":110,"rot":0,"opacity":1,"text":"Bienvenue","size":96,"color":"#FFFFFF"},
          {"id":"e2","type":"weather","x":1200,"y":100,"w":600,"h":320,"rot":0,"opacity":1,"text":"Lausanne","lat":46.5218,"lon":6.6327,"show":"days",
           "unit":"f","minMax":false,"wind":true,"font":"montserrat","size":52,"align":"center","color":"#FFFFFF","fill":"#123456"},
          {"id":"e3","type":"weather","x":0,"y":0,"w":600,"h":320,"rot":0,"opacity":1,"text":"Nulle part","lat":95,"lon":6,"show":"week"}]}
        """;

    [Fact]
    public async Task A_weather_element_keeps_its_place_and_its_forecast_reaches_the_screens()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var playlist = await CreateAsync(owner, "Accueil");

        var before = await PageAsync(owner, "/compositions/new");
        using var _ = await InstallAsync(owner);
        var composer = await PageAsync(owner, "/compositions/new");
        var (id, _) = await CreatedAsync(owner, "Accueil", WeatherPage, playlist);
        var kept = Linkivi.Playlists.Applications.ReadDocument(Assert.Single(await LibraryAsync(host, horizon)).Document).Els;
        var (_, token) = await PairAsync(host, owner, "Accueil 1", zone, playlist);
        await PublishScreensAsync(owner);
        var device = Device(host, token);
        var page = JsonNode.Parse(Assert.Single((await StateAsync(device)).Images).Composition!)!;
        var url = page["els"]![1]!["weather"]!.GetValue<string>();
        var forecast = await device.GetFromJsonAsync<PlayerWeather>(new Uri(url, UriKind.Relative), Ct);

        Assert.Contains("\"weather\":false", before, StringComparison.Ordinal);
        Assert.Contains("\"weather\":true", composer, StringComparison.Ordinal);
        Assert.NotEqual(Guid.Empty, id);
        Assert.Equal(("Lausanne", 46.52, 6.63, "days", "f", false, true), (kept[1].Text, kept[1].Lat, kept[1].Lon, kept[1].Show, kept[1].Unit, kept[1].MinMax, kept[1].Wind));
        Assert.Equal(("montserrat", 52d, "center", "#FFFFFF", "#123456"), (kept[1].Font, kept[1].Size, kept[1].Align, kept[1].Color, kept[1].Fill));
        Assert.Equal(("", null, null, "now", "c"), (kept[2].Text, kept[2].Lat, kept[2].Lon, kept[2].Show, kept[2].Unit));
        Assert.Equal(PlayerEndpoints.Prefix + "/weather/46.52_6.63", url);
        Assert.Null(page["els"]![2]!["weather"]);
        Assert.NotEmpty(forecast!.Hours);
    }

    [Fact]
    public async Task Uninstalled_its_element_leaves_the_screens_at_Publier_and_comes_back_with_it()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var playlist = await CreateAsync(owner, "Accueil");
        using var installed = await InstallAsync(owner);
        await CreatedAsync(owner, "Accueil", WeatherPage, playlist);
        var (_, token) = await PairAsync(host, owner, "Accueil 1", zone, playlist);
        await PublishScreensAsync(owner);
        var device = Device(host, token);
        var url = JsonNode.Parse(Assert.Single((await StateAsync(device)).Images).Composition!)!["els"]![1]!["weather"]!.GetValue<string>();

        using var removed = await PostAsync(owner, "/settings/apps?uninstall=weather", "uninstall-app", ("app", "weather"));
        var composer = await PageAsync(owner, "/compositions/new");
        var pending = await PageAsync(owner, "/screens");
        await PublishScreensAsync(owner);
        var gone = JsonNode.Parse(Assert.Single((await StateAsync(device)).Images).Composition!)!["els"]!.AsArray().Select(e => e!["type"]!.GetValue<string>()).ToList();
        using var refused = await device.GetAsync(new Uri(url, UriKind.Relative), Ct);
        using var again = await InstallAsync(owner);
        await PublishScreensAsync(owner);
        var back = JsonNode.Parse(Assert.Single((await StateAsync(device)).Images).Composition!)!["els"]!.AsArray().Select(e => e!["type"]!.GetValue<string>()).ToList();

        Assert.Contains("\"weather\":false", composer, StringComparison.Ordinal);
        Assert.Contains("screen-pending", pending, StringComparison.Ordinal);
        Assert.Equal(["text"], gone);
        Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
        Assert.Equal(["text", "weather", "weather"], back);
    }

    private static Task<HttpResponseMessage> InstallAsync(HttpClient client) =>
        PostAsync(client, "/settings/apps?add=true&app=Weather", "install-app", ("app", "weather"));
}
