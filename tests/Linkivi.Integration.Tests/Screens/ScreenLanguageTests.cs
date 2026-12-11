using System.Text.Json;
using Linkivi.Accounts;
using Linkivi.Integration.Tests.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>
/// The screens show dates, times and the player's notes in the organization's language, whatever the device's (players.md, rule 13;
/// organisations.md, rule 4 ter).
/// </summary>
public class ScreenLanguageTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task The_screens_follow_the_language_chosen_in_the_settings_without_publishing()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var (_, token) = await PairAsync(host, owner, "Hall", (await ZonesAsync(host, horizon))[0]);
        var device = Device(host, token);
        var before = await StateAsync(device);
        var page = await PageAsync(owner, "/organization/settings");

        await PostAsync(owner, "/organization/settings", "settings",
            ("Input.Name", "Horizon SA"), ("Input.TimeZone", "Europe/Zurich"), ("Input.DefaultContentSeconds", "10"), ("Input.Language", "en"));
        var after = await StateAsync(device);
        await PostAsync(owner, "/organization/settings", "settings",
            ("Input.Name", "Horizon SA"), ("Input.TimeZone", "Europe/Zurich"), ("Input.DefaultContentSeconds", "10"));
        await PostAsync(owner, "/organization/settings", "settings",
            ("Input.Name", "Horizon SA"), ("Input.TimeZone", "Europe/Zurich"), ("Input.DefaultContentSeconds", "10"), ("Input.Language", "de"));
        var kept = await InAsync(host, horizon, db => db.Organizations.Select(o => o.Language).SingleAsync(TestContext.Current.CancellationToken));

        Assert.Equal("fr", before.Language);
        Assert.Contains("Langue des écrans", page, StringComparison.Ordinal);
        Assert.Equal("en", after.Language);
        Assert.Equal(before.Revision, after.Revision);
        Assert.Equal("en", kept);
    }

    [Fact]
    public async Task An_organization_takes_the_language_of_the_person_who_creates_it()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await using var scope = host.Request();

        await scope.ServiceProvider.GetRequiredService<AccountService>()
            .SignUpAsync(SignUpTests.Claire("jane@atlas.test", "Atlas") with { Language = "en" }, TestContext.Current.CancellationToken);
        var (account, _) = host.LastLinkTo("jane@atlas.test");
        var atlas = await OrganizationOfAsync(host, account);

        Assert.Equal("en", await InAsync(host, atlas, db => db.Organizations.Select(o => o.Language).SingleAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task The_player_page_carries_its_texts_in_every_language_whatever_the_browser()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var client = host.CreateClient();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US");

        var page = await client.GetStringAsync(new Uri("/player", UriKind.Relative), TestContext.Current.CancellationToken);
        var start = page.IndexOf("id=\"player-languages\">", StringComparison.Ordinal) + "id=\"player-languages\">".Length;
        var languages = JsonDocument.Parse(page[start..page.IndexOf("</script>", start, StringComparison.Ordinal)]).RootElement;

        Assert.Contains("<html lang=\"en\" translate=\"no\">", page, StringComparison.Ordinal);
        Assert.Contains("<meta name=\"google\" content=\"notranslate\" />", page, StringComparison.Ordinal);
        Assert.Equal("Offline", languages.GetProperty("en").GetProperty("Offline").GetString());
        Assert.Equal("Hors ligne", languages.GetProperty("fr").GetProperty("Offline").GetString());
    }
}
