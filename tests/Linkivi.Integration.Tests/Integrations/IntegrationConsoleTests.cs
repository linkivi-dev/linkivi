using System.Net;
using System.Security.Cryptography;
using Linkivi.Integrations;
using Linkivi.Integrations.Checks;
using Linkivi.Integrations.Contracts;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Integrations.IntegrationSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Integrations;

/// <summary>Console › Intégrations, with the fake providers (administration.md, rules 10 to 16; ADR 0035).</summary>
public class IntegrationConsoleTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>The values of an attribute in a page, in order.</summary>
    private static string[] Values(string page, string attribute) =>
        [.. System.Text.RegularExpressions.Regex.Matches(page, attribute + "=\"([^\"]+)\"").Select(m => m.Groups[1].Value)];

    [Fact]
    public async Task Only_the_Linkivi_team_opens_the_page_and_changes_a_provider()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var team = await host.SignedInClientAsync(Team);
        var owner = await host.SignedInClientAsync(Owner);

        var page = await PageAsync(team, Page);
        using var refused = await owner.GetAsync(new Uri(Page, UriKind.Relative), Token);
        using var anonymous = await host.CreateClient().GetAsync(new Uri(Page, UriKind.Relative), Token);
        using var forged = await PlugAsync(owner, "/settings/apps", "canva", "save", ("ClientId", "OC-abc"), ("Secret", "cnvca-secret"));

        Assert.Equal(["Storage", "Payment", "Apps", "SignIn"], Values(page, "data-block"));
        Assert.Contains("No provider is plugged in.", page, StringComparison.Ordinal);
        Assert.Equal(10, Values(page, "data-provider").Distinct().Count());
        Assert.NotEqual(HttpStatusCode.OK, refused.StatusCode);
        Assert.StartsWith("/organizations", refused.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, forged.StatusCode);
        Assert.Null(await ReadAsync(host, i => i.GetAsync("canva", Token)));
    }

    [Fact]
    public async Task Refused_credentials_are_never_saved_and_accepted_ones_apply_at_once_with_the_secret_protected()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);

        var tested = await TextAsync(await PlugAsync(team, "canva", "test", ("ClientId", "OC-abc"), ("Secret", "cnvca-secret")));
        var refused = await TextAsync(await PlugAsync(team, "canva", "save", ("ClientId", "OC-abc"), ("Secret", "refuse-this")));
        var notSaved = await ReadAsync(host, i => i.GetAsync("canva", Token));
        using var saved = await PlugAsync(team, "canva", "save", ("ClientId", "OC-abc"), ("Secret", "cnvca-secret"));
        var list = await PageAsync(team, Where(saved));
        var window = await PageAsync(team, $"{Page}?plug=canva");
        var (row, events) = await RowAsync(host, "canva");

        Assert.Contains("Canva accepts this client id and this secret. Nothing is saved yet.", tested, StringComparison.Ordinal);
        Assert.DoesNotContain("cnvca-secret", tested, StringComparison.Ordinal);
        Assert.Contains("Refused by Canva: invalid_client", refused, StringComparison.Ordinal);
        Assert.Null(notSaved);
        Assert.Equal($"{Page}?done=plugged&key=canva", Where(saved));
        Assert.Contains("Canva is plugged in.", list, StringComparison.Ordinal);
        Assert.Contains("Plugged in", list, StringComparison.Ordinal);
        Assert.Contains("Saved on", window, StringComparison.Ordinal);
        Assert.DoesNotContain("cnvca-secret", window, StringComparison.Ordinal);
        Assert.Contains($"Plugged in · {Team}", window, StringComparison.Ordinal);
        Assert.DoesNotContain("cnvca-secret", row!.Secret, StringComparison.Ordinal);
        Assert.Equal(new ProviderCredentials("OC-abc", "cnvca-secret"), await ReadAsync(host, i => i.GetAsync("canva", Token)));
        Assert.True(await ReadAsync(host, i => i.IsOnAsync("canva", ProviderUse.Apps, Token)));
        Assert.False(await ReadAsync(host, i => i.IsOnAsync("canva", ProviderUse.SignIn, Token)));
        Assert.Equal([ProviderAction.Plugged], events.Select(e => e.Action));
    }

    [Fact]
    public async Task Switches_secret_and_unplugging_are_journaled_and_unplugging_removes_the_credentials()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);
        using var _ = await PlugAsync(team, "microsoft", "save", ("ClientId", "3f6c2a91"), ("Secret", "first-secret"));

        using var off = await PlugAsync(team, "microsoft", "save", ("ClientId", "3f6c2a91"), ("SignIn", "on"));
        var appsOff = await ReadAsync(host, i => i.IsOnAsync("microsoft", ProviderUse.Apps, Token));
        using var replaced = await PlugAsync(team, "microsoft", "save", ("ClientId", "3f6c2a91"), ("Secret", "second-secret"), ("SignIn", "on"), ("Apps", "on"));
        var credentials = await ReadAsync(host, i => i.GetAsync("microsoft", Token));
        var confirm = await PageAsync(team, $"{Page}?unplug=microsoft");
        using var unplugged = await PostAsync(team, $"{Page}?unplug=microsoft", "unplug");
        var (row, events) = await RowAsync(host, "microsoft");

        Assert.Equal($"{Page}?done=saved&key=microsoft", Where(off));
        Assert.False(appsOff);
        Assert.Equal("second-secret", credentials?.ClientSecret);
        Assert.Contains("The « Sign in with Microsoft » button leaves the sign-in page.", confirm, StringComparison.Ordinal);
        Assert.Contains("The client id and the secret are removed from Linkivi.", confirm, StringComparison.Ordinal);
        Assert.Equal($"{Page}?done=unplugged&key=microsoft", Where(unplugged));
        Assert.Null(row);
        Assert.Null(await ReadAsync(host, i => i.GetAsync("microsoft", Token)));
        Assert.Equal([ProviderAction.Plugged, ProviderAction.AppsOff], events.Take(2).Select(e => e.Action));
        Assert.Equal([ProviderAction.SecretReplaced, ProviderAction.AppsOn], events.Skip(2).Take(2).Select(e => e.Action).Order());
        Assert.Equal(ProviderAction.Unplugged, events[^1].Action);
        Assert.All(events, e => Assert.Equal(Team, e.By));
    }

    [Fact]
    public async Task The_servers_configuration_wins_its_fields_are_greyed_and_only_the_switches_change()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync(), ("Slack:ClientId", "4815162342.108"), ("Slack:ClientSecret", "slack-secret"));
        var team = await host.SignedInClientAsync(Team);

        var list = await PageAsync(team, Page);
        var window = await PageAsync(team, $"{Page}?plug=slack");
        using var saved = await PlugAsync(team, "slack", "save", ("ClientId", "other"), ("Secret", "other-secret"), ("Apps", "on"));
        var credentials = await ReadAsync(host, i => i.GetAsync("slack", Token));
        var signIn = await ReadAsync(host, i => i.IsOnAsync("slack", ProviderUse.SignIn, Token));
        using var unplug = await PostAsync(team, $"{Page}?unplug=slack", "unplug");

        Assert.Contains("Set on the server", list, StringComparison.Ordinal);
        Assert.Contains("Slack__ClientId, Slack__ClientSecret", list, StringComparison.Ordinal);
        Assert.Contains("value=\"4815162342.108\" disabled", window, StringComparison.Ordinal);
        Assert.DoesNotContain("slack-secret", window, StringComparison.Ordinal);
        Assert.DoesNotContain("?unplug=slack", window, StringComparison.Ordinal);
        Assert.Equal($"{Page}?done=saved&key=slack", Where(saved));
        Assert.Equal(new ProviderCredentials("4815162342.108", "slack-secret"), credentials);
        Assert.False(signIn);
        Assert.NotNull(await ReadAsync(host, i => i.GetAsync("slack", Token)));
    }

    [Fact]
    public async Task Apple_takes_a_private_key_file_kept_as_a_secret()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var pem = key.ExportPkcs8PrivateKeyPem();

        var notAKey = await TextAsync(await PlugAsync(team, "apple", "save", ("ClientId", "com.linkivi.connexion"), ("TeamId", "8KQ2ZL7M4N"), ("KeyId", "7QX4M2B9TA"),
            ("KeyFile", "not a key")));
        var missing = await TextAsync(await PlugAsync(team, "apple", "save", ("ClientId", "com.linkivi.connexion"), ("KeyFile", pem)));
        using var saved = await PlugAsync(team, "apple", "save", ("ClientId", "com.linkivi.connexion"), ("TeamId", "8KQ2ZL7M4N"), ("KeyId", "7QX4M2B9TA"), ("KeyFile", pem));
        var window = await PageAsync(team, $"{Page}?plug=apple");

        Assert.Contains("This file is not a .p8 private key.", notAKey, StringComparison.Ordinal);
        Assert.Contains("Fill in the three ids and choose the private key.", missing, StringComparison.Ordinal);
        Assert.Equal($"{Page}?done=plugged&key=apple", Where(saved));
        Assert.Equal(new ProviderCredentials("com.linkivi.connexion", pem, "8KQ2ZL7M4N", "7QX4M2B9TA"), await ReadAsync(host, i => i.GetAsync("apple", Token)));
        Assert.DoesNotContain("PRIVATE KEY", window, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_later_refusal_of_the_saved_credentials_shows_Credentials_refused()
    {
        var check = new SwitchableCheck();
        await using var host = new Accounts.AccountsHost(await postgres.CreateDatabaseAsync(),
            ("Platform:SuperAdmin:Email", Team), ("Platform:SuperAdmin:Password", "horizon-2026"), ("Platform:SuperAdmin:Name", "Équipe Linkivi"))
        {
            Services = s => s.AddSingleton<ICredentialsCheck>(check),
        };
        var team = await host.SignedInClientAsync(Team);
        using var _ = await PlugAsync(team, "github", "save", ("ClientId", "Iv1.8a61f9b3a7aba766"), ("Secret", "github-secret"));

        check.Next = new CheckResult(CheckOutcome.Refused, "incorrect_client_credentials");
        var tested = await TextAsync(await PlugAsync(team, "github", "test", ("ClientId", "Iv1.8a61f9b3a7aba766")));
        var list = await PageAsync(team, Page);
        var window = await PageAsync(team, $"{Page}?plug=github");
        var stillOn = await ReadAsync(host, i => i.IsOnAsync("github", ProviderUse.SignIn, Token));

        Assert.Contains("Refused by GitHub: incorrect_client_credentials", tested, StringComparison.Ordinal);
        Assert.Contains("Credentials refused", list, StringComparison.Ordinal);
        Assert.Contains("Last try on", list, StringComparison.Ordinal);
        Assert.Contains(">Fix</a>", list, StringComparison.Ordinal);
        Assert.Contains("GitHub refused the saved credentials on", window, StringComparison.Ordinal);
        Assert.True(stillOn);
    }

    /// <summary>A provider whose next answer the test chooses: accepted until told otherwise.</summary>
    private sealed class SwitchableCheck : ICredentialsCheck
    {
        public CheckResult Next { get; set; } = new(CheckOutcome.Accepted, "invalid_grant");

        public Task<CheckResult> CheckAsync(ShippedProvider provider, ProviderCredentials credentials, string callback, CancellationToken cancellationToken) =>
            Task.FromResult(Next);
    }
}
