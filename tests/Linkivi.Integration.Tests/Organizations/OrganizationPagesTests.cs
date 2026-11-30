using System.Net;
using Linkivi.Accounts.Contracts;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Modularity;
using Linkivi.Organizations;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Management;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Integration.Tests.Organizations;

public class OrganizationPagesTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task The_owner_creates_renames_and_deletes_a_zone()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var client = await host.SignedInClientAsync(Owner);

        await PostAsync(client, "/organization/zones?new=true", "create-zone", ("Input.Name", "  Accueil "));
        var accueil = await ZoneIdAsync(host, claire, "Accueil");
        await PostAsync(client, $"/organization/zones?rename={accueil}", "rename-zone", ("Input.Name", "Hall"));
        var listed = await client.GetStringAsync(new Uri("/organization/zones", UriKind.Relative), TestContext.Current.CancellationToken);
        var deleted = await PostAsync(client, $"/organization/zones?delete={accueil}", "delete-zone");

        Assert.Contains("Hall", listed, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);
        Assert.Equal(["Défaut"], await ZoneNamesAsync(host, claire));
    }

    [Fact]
    public async Task A_zone_name_is_unique_without_case_and_has_at_most_sixty_characters()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var client = await host.SignedInClientAsync(Owner);
        await PostAsync(client, "/organization/zones?new=true", "create-zone", ("Input.Name", "Siège"));

        var taken = await PostAsync(client, "/organization/zones?new=true", "create-zone", ("Input.Name", "SIÈGE"));
        var tooLong = await PostAsync(client, "/organization/zones?new=true", "create-zone", ("Input.Name", new string('x', 61)));
        var empty = await PostAsync(client, "/organization/zones?new=true", "create-zone", ("Input.Name", "  "));

        Assert.Contains("Une zone s'appelle déjà « SIÈGE ».", await TextAsync(taken), StringComparison.Ordinal);
        Assert.Contains("60 caractères au plus.", await TextAsync(tooLong), StringComparison.Ordinal);
        Assert.Contains("Donnez un nom à la zone.", await TextAsync(empty), StringComparison.Ordinal);
        Assert.Equal(["Défaut", "Siège"], await ZoneNamesAsync(host, claire));
    }

    [Fact]
    public async Task The_default_zone_can_be_renamed_but_not_deleted()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var client = await host.SignedInClientAsync(Owner);
        var defaultZone = await ZoneIdAsync(host, claire, "Défaut");

        await PostAsync(client, $"/organization/zones?rename={defaultZone}", "rename-zone", ("Input.Name", "Hall"));
        await PostAsync(client, $"/organization/zones?delete={defaultZone}", "delete-zone");

        Assert.Equal(["Hall"], await ZoneNamesAsync(host, claire));
    }

    [Fact]
    public async Task The_settings_are_checked_and_only_change_the_current_organization()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var paul = await host.VerifiedAccountAsync("paul@atlas.test", "Atlas");
        var client = await host.SignedInClientAsync(Owner);

        var refused = await PostAsync(client, "/organization/settings", "settings",
            ("Input.Name", "Horizon"), ("Input.TimeZone", "Europe/Paris"), ("Input.DefaultContentSeconds", "3601"));
        var saved = await PostAsync(client, "/organization/settings", "settings",
            ("Input.Name", "Horizon Group"), ("Input.TimeZone", "Europe/Paris"), ("Input.DefaultContentSeconds", "25"));

        Assert.Contains("Entre 1 et 3\u202f600 secondes.", await TextAsync(refused), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal(("Horizon Group", "Europe/Paris", 25), await SettingsAsync(host, claire));
        Assert.Equal("Atlas", (await SettingsAsync(host, paul)).Name);
    }

    [Fact]
    public async Task An_editor_sees_who_to_ask_and_cannot_change_zones()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var paul = await host.VerifiedAccountAsync("paul@atlas.test", "Atlas");
        var horizon = await OrganizationOfAsync(host, claire);
        await AddMemberAsync(host, horizon, paul, MemberRole.Editor);
        var client = await host.SignedInClientAsync("paul@atlas.test");
        await SelectAsync(client, horizon);

        var page = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri("/organization/zones", UriKind.Relative), TestContext.Current.CancellationToken));
        await PostAsync(client, "/organization/zones?new=true", "create-zone", ("Input.Name", "Accueil"));
        var home = await client.GetStringAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Contains("Cette page est réservée aux administrateurs", page, StringComparison.Ordinal);
        Assert.Contains("Dans Horizon SA, vous êtes Éditeur.", page, StringComparison.Ordinal);
        Assert.Contains("Claire Martin (propriétaire)", page, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/organization\"", home, StringComparison.Ordinal);
        Assert.Equal(["Défaut"], await ZoneNamesAsync(host, claire));
    }

    [Theory]
    [InlineData(MemberRole.Editor, "create")]
    [InlineData(MemberRole.Editor, "rename")]
    [InlineData(MemberRole.Editor, "delete")]
    [InlineData(MemberRole.Editor, "settings")]
    [InlineData(MemberRole.Viewer, "create")]
    [InlineData(MemberRole.Viewer, "rename")]
    [InlineData(MemberRole.Viewer, "delete")]
    [InlineData(MemberRole.Viewer, "settings")]
    public async Task Only_the_owner_and_administrators_can_post_the_organization_forms(MemberRole role, string form)
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var paul = await host.VerifiedAccountAsync("paul@atlas.test", "Atlas");
        var horizon = await OrganizationOfAsync(host, claire);
        await AddMemberAsync(host, horizon, paul, role);
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var client = await host.SignedInClientAsync("paul@atlas.test");
        await SelectAsync(client, horizon);
        var token = await AccountsHost.FormTokenAsync(client, "/");

        var (path, handler, fields) = form switch
        {
            "create" => ("/organization/zones?new=true", "create-zone", new Dictionary<string, string> { ["Input.Name"] = "Siège" }),
            "rename" => ($"/organization/zones?rename={accueil}", "rename-zone", new Dictionary<string, string> { ["Input.Name"] = "Hall" }),
            "delete" => ($"/organization/zones?delete={accueil}", "delete-zone", []),
            _ => ("/organization/settings", "settings", new Dictionary<string, string>
            {
                ["Input.Name"] = "Pris",
                ["Input.TimeZone"] = "Europe/Paris",
                ["Input.DefaultContentSeconds"] = "30",
            }),
        };
        fields["_handler"] = handler;
        fields["__RequestVerificationToken"] = token;
        var response = await client.PostAsync(new Uri(path, UriKind.Relative), new FormUrlEncodedContent(fields), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["Accueil", "Défaut"], await ZoneNamesAsync(host, claire));
        Assert.Equal("Horizon SA", (await SettingsAsync(host, claire)).Name);
    }

    [Fact]
    public async Task An_owner_cannot_rename_or_delete_a_zone_of_another_organization()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var paul = await host.VerifiedAccountAsync("paul@atlas.test", "Atlas");
        var atlasZone = await AddZoneAsync(host, await OrganizationOfAsync(host, paul), "Entrepôt");
        var client = await host.SignedInClientAsync(Owner);
        var token = await AccountsHost.FormTokenAsync(client, "/");

        var page = await client.GetStringAsync(new Uri($"/organization/zones?rename={atlasZone}", UriKind.Relative), TestContext.Current.CancellationToken);
        var rename = await client.PostAsync(new Uri($"/organization/zones?rename={atlasZone}", UriKind.Relative), new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["_handler"] = "rename-zone",
            ["__RequestVerificationToken"] = token,
            ["Input.Name"] = "Pris",
        }), TestContext.Current.CancellationToken);
        var delete = await client.PostAsync(new Uri($"/organization/zones?delete={atlasZone}", UriKind.Relative), new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["_handler"] = "delete-zone",
            ["__RequestVerificationToken"] = token,
        }), TestContext.Current.CancellationToken);

        Assert.Contains("Cette zone n", WebUtility.HtmlDecode(page), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, rename.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, delete.StatusCode);
        Assert.Equal(["Défaut", "Entrepôt"], await ZoneNamesAsync(host, paul));
    }

    [Fact]
    public async Task The_zone_service_never_deletes_the_default_zone()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, claire);
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(horizon);
        var db = scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>();
        var zones = new ZoneService(db, new OrganizationAccess(new Manager(horizon)));
        var defaultZone = (await zones.ListAsync(TestContext.Current.CancellationToken)).Single();

        Assert.Equal(ZoneOutcome.DefaultZone, await zones.DeleteAsync(defaultZone.Id, TestContext.Current.CancellationToken));
        Assert.Equal(ZoneOutcome.NotFound, await zones.DeleteAsync(Guid.NewGuid(), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task The_menu_shows_organization_to_the_owner()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var client = await host.SignedInClientAsync(Owner);

        var home = await client.GetStringAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);
        var index = await client.GetAsync(new Uri("/organization", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Contains("href=\"/organization\"", home, StringComparison.Ordinal);
        Assert.Equal("/organization/zones", index.Headers.Location?.AbsolutePath);
    }

    [Fact]
    public async Task The_organizations_table_only_shows_the_current_organization()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        await host.VerifiedAccountAsync("paul@atlas.test", "Atlas");
        var horizon = await OrganizationOfAsync(host, claire);
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(horizon);

        var names = await scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>().Organizations
            .Select(o => o.Name).ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["Horizon SA"], names);
    }

    [Theory]
    [InlineData("Europe/Zurich", "Europe/Zurich")]
    [InlineData("Nowhere/Unknown", "UTC")]
    public async Task The_time_zone_given_at_sign_up_is_one_the_settings_offer(string browser, string expected)
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await using var scope = host.Request();
        var directory = scope.ServiceProvider.GetRequiredService<IOrganizationDirectory>();

        var id = await directory.CreateWithOwnerAsync(new NewOrganization("Atlas", browser, Guid.NewGuid(), "en"), TestContext.Current.CancellationToken);
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(id);
        var stored = await scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>().Organizations
            .Select(o => o.TimeZone).SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(expected, stored);
        Assert.True(Linkivi.Organizations.Management.TimeZones.IsKnown(stored));
    }

    /// <summary>Posts a form of the page as the browser does, with the page's anti-forgery token.</summary>
    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string path, string handler, params (string Key, string Value)[] fields)
    {
        var token = await AccountsHost.FormTokenAsync(client, path);
        var form = new Dictionary<string, string> { ["_handler"] = handler, ["__RequestVerificationToken"] = token };
        foreach (var (key, value) in fields)
        {
            form[key] = value;
        }

        return await client.PostAsync(new Uri(path, UriKind.Relative), new FormUrlEncodedContent(form), TestContext.Current.CancellationToken);
    }

    private static async Task<string> TextAsync(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

    private static async Task SelectAsync(HttpClient client, Guid organization)
    {
        var token = await AccountsHost.FormTokenAsync(client, "/organizations");
        await client.PostAsync(new Uri("/organizations/select", UriKind.Relative), new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["organizationId"] = organization.ToString(),
        }), TestContext.Current.CancellationToken);
    }

    private static async Task<Guid> OrganizationOfAsync(AccountsHost host, Guid account)
    {
        await using var scope = host.Request();
        return (await scope.ServiceProvider.GetRequiredService<IOrganizationDirectory>().ListMembershipsAsync(account, TestContext.Current.CancellationToken))[0].OrganizationId;
    }

    private static async Task AddMemberAsync(AccountsHost host, Guid organization, Guid account, MemberRole role)
    {
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        var db = scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>();
        db.Memberships.Add(new Membership { Id = Guid.CreateVersion7(), AccountId = account, Role = role, CreatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<OrganizationsDbContext> ContextOfAsync(AsyncServiceScope scope, AccountsHost host, Guid account)
    {
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(await OrganizationOfAsync(host, account));
        return scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>();
    }

    private static async Task<Guid> AddZoneAsync(AccountsHost host, Guid organization, string name)
    {
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        var db = scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>();
        var zone = new Zone { Id = Guid.CreateVersion7(), Name = name, NormalizedName = name.ToUpperInvariant() };
        db.Zones.Add(zone);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return zone.Id;
    }

    /// <summary>An owner of the organization, as the session would describe them.</summary>
    private sealed class Manager(Guid organization) : ISignedInPerson
    {
        public AccountSummary? Account => null;

        public IReadOnlyList<MembershipSummary> Memberships => [Organization];

        public MembershipSummary Organization { get; } = new(organization, "Horizon SA", MemberRole.Owner);

        MembershipSummary? ISignedInPerson.Organization => Organization;
    }

    private static async Task<List<string>> ZoneNamesAsync(AccountsHost host, Guid account)
    {
        await using var scope = host.Request();
        var db = await ContextOfAsync(scope, host, account);
        return await db.Zones.OrderBy(z => z.Name).Select(z => z.Name).ToListAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<Guid> ZoneIdAsync(AccountsHost host, Guid account, string name)
    {
        await using var scope = host.Request();
        var db = await ContextOfAsync(scope, host, account);
        return await db.Zones.Where(z => z.Name == name).Select(z => z.Id).SingleAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<(string Name, string TimeZone, int Seconds)> SettingsAsync(AccountsHost host, Guid account)
    {
        await using var scope = host.Request();
        var db = await ContextOfAsync(scope, host, account);
        var organization = await db.Organizations.SingleAsync(TestContext.Current.CancellationToken);
        return (organization.Name, organization.TimeZone, organization.DefaultContentSeconds);
    }
}
