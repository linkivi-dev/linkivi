using System.Text.RegularExpressions;
using Linkivi.Integration.Tests.Accounts;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>The page /player and every state name the build the server serves, so a screen running an older player reloads (players.md, rule 11 bis).</summary>
public partial class PlayerBuildTests(PostgresFixture postgres)
{
    [Fact]
    public async Task The_page_and_the_state_name_the_same_build_of_the_player()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("claire@horizon-sa.test", "Horizon SA"));
        var owner = await host.SignedInClientAsync("claire@horizon-sa.test");
        var (_, token) = await PairAsync(host, owner, "Hall", (await ZonesAsync(host, horizon))[0]);

        var page = await host.CreateClient().GetStringAsync(new Uri("/player", UriKind.Relative), TestContext.Current.CancellationToken);
        var state = await StateAsync(Device(host, token));

        var build = Build().Match(page).Groups[1].Value;
        Assert.Matches("^[0-9a-f]{12}$", build);
        Assert.Equal(build, state.Build);
    }

    [GeneratedRegex("data-build=\"([^\"]*)\"")]
    private static partial Regex Build();
}
