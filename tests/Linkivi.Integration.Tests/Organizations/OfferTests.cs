using Linkivi.Accounts.Contracts;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Offers;
using Linkivi.Playlists;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Organizations;

/// <summary>Free is a 7-day trial, then the organization is suspended, read only, and erased 30 days later (facturation.md, rules 1 to 4).</summary>
public class OfferTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";

    [Fact]
    public async Task A_new_account_starts_in_Free_for_seven_days_with_the_days_left_on_its_offer_page()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync(), ("Plans:NewAccounts", "Free"));
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, claire);
        var organization = await InAsync(host, horizon, db => db.Organizations.SingleAsync(TestContext.Current.CancellationToken));

        var page = await PageAsync(await host.SignedInClientAsync(Owner), "/organization/offer");

        Assert.Equal(Plan.Free, organization.Plan);
        Assert.Equal(OfferStatus.FreeDays, (organization.FreeEndsAt!.Value - organization.CreatedAt).TotalDays, 3);
        Assert.Contains("data-days-left=\"7\"", page, StringComparison.Ordinal);
        Assert.Contains("Choisir une offre", page, StringComparison.Ordinal);
        Assert.Contains("data-offer-banner=\"7\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task At_the_end_of_Free_the_owner_only_reads_and_an_editor_is_told_whom_to_contact()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, claire) = await FreeTeamAsync(host, DateTimeOffset.UtcNow.AddMinutes(-1));

        await RunAsync(host, DateTimeOffset.UtcNow);
        var membership = await MembershipOfAsync(host, claire);
        var owner = await host.SignedInClientAsync(Owner);
        var offer = await PageAsync(owner, "/organization/offer");
        var playlists = await PageAsync(owner, "/playlists");
        var editor = await PageAsync(await host.SignedInClientAsync(Paul), "/organizations");
        var refused = await CreatePlaylistAsync(owner);

        Assert.Equal(Suspension.FreeEnded, (await OrganizationAsync(host, horizon)).Suspension);
        Assert.True(membership!.ReadOnly);
        Assert.Contains("data-offer-state=\"suspended\"", offer, StringComparison.Ordinal);
        Assert.Contains("data-offer-banner=\"suspended\"", playlists, StringComparison.Ordinal);
        Assert.DoesNotContain("Nouvelle liste", playlists, StringComparison.Ordinal);
        Assert.Contains("Le compte de Horizon SA est suspendu. Pour le réactiver, contactez Claire Martin, propriétaire.", editor, StringComparison.Ordinal);
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, refused.StatusCode);
    }

    [Fact]
    public async Task The_owner_is_reminded_7_days_then_1_day_before_the_erasure_once_each()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var ended = DateTimeOffset.UtcNow.AddMinutes(-1);
        await FreeTeamAsync(host, ended);
        await RunAsync(host, DateTimeOffset.UtcNow);
        var erasedAt = ended.AddDays(OfferStatus.KeptDays);

        await RunAsync(host, erasedAt.AddDays(-8));
        var none = Reminders(host);
        await RunAsync(host, erasedAt.AddDays(-7));
        await RunAsync(host, erasedAt.AddDays(-6));
        var first = Reminders(host);
        await RunAsync(host, erasedAt.AddDays(-1));
        await RunAsync(host, erasedAt.AddHours(-1));

        Assert.Equal(0, none);
        Assert.Equal(1, first);
        Assert.Equal(2, Reminders(host));
    }

    [Fact]
    public async Task Thirty_days_after_the_end_of_Free_its_data_and_accounts_are_erased_and_another_organization_keeps_everything()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, _, paul) = await FreeTeamWithPaulAsync(host, DateTimeOffset.UtcNow.AddMinutes(-1));
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("lea@atlas.test", "Atlas"));
        await CreatePlaylistAsync(await host.SignedInClientAsync("lea@atlas.test"));
        await CreatePlaylistAsync(await host.SignedInClientAsync(Owner));
        await RunAsync(host, DateTimeOffset.UtcNow);
        var files = Directory.CreateDirectory(Path.Combine(host.MediaRoot, horizon.ToString("N")));
        await File.WriteAllTextAsync(Path.Combine(files.FullName, "a.jpg"), "x", TestContext.Current.CancellationToken);

        await RunAsync(host, DateTimeOffset.UtcNow.AddDays(OfferStatus.KeptDays - 1));
        var kept = await CountAsync(host, horizon);
        await RunAsync(host, DateTimeOffset.UtcNow.AddDays(OfferStatus.KeptDays).AddMinutes(1));

        Assert.Equal(1, kept);
        Assert.Equal(0, await CountAsync(host, horizon));
        Assert.Null(await MembershipOfAsync(host, paul));
        Assert.False(Directory.Exists(files.FullName));
        await using var scope = host.Request();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<IAccountDirectory>().FindAsync([paul], TestContext.Current.CancellationToken));
        Assert.Equal(1, await CountAsync(host, atlas));
        Assert.Equal(0, await PlaylistsOfAsync(scope, horizon));
        Assert.Equal(1, await PlaylistsOfAsync(scope, atlas));
    }

    [Fact]
    public async Task A_paid_offer_has_no_end_and_is_never_suspended_by_time()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));

        await RunAsync(host, DateTimeOffset.UtcNow.AddYears(1));
        var page = await PageAsync(await host.SignedInClientAsync(Owner), "/organization/offer");

        Assert.Equal(Suspension.None, (await OrganizationAsync(host, horizon)).Suspension);
        Assert.Contains("Sans date de fin.", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-offer-banner", page, StringComparison.Ordinal);
    }

    /// <summary>Claire owns Horizon SA in Free until <paramref name="freeEndsAt"/>; Paul is its editor. Returns Horizon SA and Claire, then Paul.</summary>
    private static async Task<(Guid Horizon, Guid Claire)> FreeTeamAsync(AccountsHost host, DateTimeOffset freeEndsAt) =>
        (await FreeTeamWithPaulAsync(host, freeEndsAt)) is var (horizon, claire, _) ? (horizon, claire) : default;

    private static async Task<(Guid Horizon, Guid Claire, Guid Paul)> FreeTeamWithPaulAsync(AccountsHost host, DateTimeOffset freeEndsAt)
    {
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, claire);
        var paul = await host.VerifiedAccountAsync(Paul, "Atlas");
        await AddMemberAsync(host, horizon, paul, MemberRole.Editor);
        await InAsync(host, horizon, async db =>
        {
            var organization = await db.Organizations.SingleAsync(TestContext.Current.CancellationToken);
            (organization.Plan, organization.FreeEndsAt) = (Plan.Free, freeEndsAt);
            return await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
        return (horizon, claire, paul);
    }

    private static async Task RunAsync(AccountsHost host, DateTimeOffset now)
    {
        await using var scope = host.Request();
        await OfferLifecycle.RunAsync(scope.ServiceProvider, now, TestContext.Current.CancellationToken);
    }

    private static Task<Organization> OrganizationAsync(AccountsHost host, Guid organization) =>
        InAsync(host, organization, db => db.Organizations.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken));

    private static Task<int> CountAsync(AccountsHost host, Guid organization) =>
        InAsync(host, organization, db => db.Organizations.IgnoreQueryFilters().CountAsync(o => o.Id == organization, TestContext.Current.CancellationToken));

    private static Task<int> PlaylistsOfAsync(AsyncServiceScope scope, Guid organization) =>
        scope.ServiceProvider.GetRequiredService<PlaylistsDbContext>().Playlists.IgnoreQueryFilters()
            .CountAsync(p => p.OrganizationId == organization, TestContext.Current.CancellationToken);

    private static int Reminders(AccountsHost host) => host.Outbox.Sent.Count(m => m.To == Owner && m.Subject.StartsWith("Les données de Horizon SA", StringComparison.Ordinal));

    /// <summary>Posts « Nouvelle liste » as the browser would.</summary>
    private static Task<HttpResponseMessage> CreatePlaylistAsync(HttpClient client) =>
        PostAsync(client, "/playlists?new=true", "new-playlist", ("Input.Name", "Accueil"));
}
