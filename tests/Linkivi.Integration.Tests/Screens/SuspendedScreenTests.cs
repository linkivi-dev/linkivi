using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>A screen of a suspended organization shows « Compte suspendu » and comes back once reactivated (facturation.md, rule 4).</summary>
public class SuspendedScreenTests(PostgresFixture postgres)
{
    [Fact]
    public async Task A_suspended_organization_sends_its_screens_an_empty_suspended_state_then_their_content_again()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("claire@horizon-sa.test", "Horizon SA"));
        var owner = await host.SignedInClientAsync("claire@horizon-sa.test");
        var (_, token) = await PairAsync(host, owner, "Hall", (await ZonesAsync(host, horizon))[0]);
        var before = await StateAsync(Device(host, token));

        await SuspendAsync(host, horizon, Suspension.FreeEnded);
        var suspended = await StateAsync(Device(host, token));
        await SuspendAsync(host, horizon, Suspension.None);
        var back = await StateAsync(Device(host, token));

        Assert.Null(before.Suspended);
        Assert.True(suspended.Suspended);
        Assert.Empty(suspended.Images);
        Assert.Null(suspended.Widgets);
        Assert.NotEqual(before.Revision, suspended.Revision);
        Assert.Equal(before.Revision, back.Revision);
        Assert.Null(back.Suspended);
    }

    private static Task<int> SuspendAsync(AccountsHost host, Guid organization, Suspension suspension) =>
        InAsync(host, organization, db => db.Organizations.ExecuteUpdateAsync(
            o => o.SetProperty(x => x.Suspension, suspension).SetProperty(x => x.SuspendedAt, DateTimeOffset.UtcNow), TestContext.Current.CancellationToken));
}
