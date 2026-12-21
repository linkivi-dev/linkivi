using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Notifications.Settings;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Notifications;

/// <summary>Console › E-mails (administration.md, rule 21; ADR 0040), with the fake transport.</summary>
public class EmailSettingsTests(PostgresFixture postgres)
{
    private const string Team = "equipe@linkivi.test";
    private const string Owner = "claire@horizon-sa.test";
    private const string Page = "/console/emails";

    [Fact]
    public async Task The_team_tests_then_saves_an_SMTP_server_which_sending_then_uses_and_the_password_is_never_shown()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var team = await host.SignedInClientAsync(Team);
        var owner = await host.SignedInClientAsync(Owner);
        (string, string)[] values = [("Input.Host", "smtp.example.com"), ("Input.Port", "587"), ("Input.UserName", "linkivi@example.com"),
            ("Input.From", "Linkivi <linkivi@example.com>"), ("Input.To", "julie@sirius.test")];

        var empty = await PageAsync(team, Page);
        var refusedByOwner = await owner.GetAsync(new Uri(Page, UriKind.Relative), TestContext.Current.CancellationToken);
        var noPassword = await TextAsync(await PostAsync(team, Page, "email-settings", [.. values, ("Input.Action", "save")]));
        var refused = await TextAsync(await PostAsync(team, Page, "email-settings", [.. values, ("Input.Password", FakeTransport.RefusedPassword), ("Input.Action", "test")]));
        var unreachable = await TextAsync(await PostAsync(team, Page, "email-settings", [.. values.Skip(1), ("Input.Host", "smtp.example.invalid"), ("Input.Password", "app-password"), ("Input.Action", "save")]));
        var tested = await TextAsync(await PostAsync(team, Page, "email-settings", [.. values, ("Input.Password", "app-password"), ("Input.Action", "test")]));
        var testMail = host.Outbox.LastTo("julie@sirius.test");
        var saved = await TextAsync(await PostAsync(team, Page, "email-settings", [.. values, ("Input.Password", "app-password"), ("Input.Action", "save")]));
        var keptPassword = await TextAsync(await PostAsync(team, Page, "email-settings", [.. values.Where(v => v.Item1 != "Input.Port"), ("Input.Port", "465"), ("Input.Action", "save")]));
        var used = await host.Service<EmailSettingsSource>().GetAsync(TestContext.Current.CancellationToken);

        Assert.Contains("data-email-state=\"none\"", empty, StringComparison.Ordinal);
        Assert.Contains("data-email-fake", empty, StringComparison.Ordinal);
        Assert.NotEqual(HttpStatusCode.OK, refusedByOwner.StatusCode);
        Assert.Contains("Type the password of this user.", noPassword, StringComparison.Ordinal);
        Assert.Contains("The server refused the user name or password.", refused, StringComparison.Ordinal);
        Assert.Contains("The server cannot be reached", unreachable, StringComparison.Ordinal);
        Assert.Contains("Test e-mail kept on the server", tested, StringComparison.Ordinal);
        Assert.Equal("Linkivi: test e-mail", testMail?.Subject);
        Assert.Contains("E-mail settings saved.", saved, StringComparison.Ordinal);
        Assert.Contains($"by {Team}", saved, StringComparison.Ordinal);
        Assert.DoesNotContain("app-password", saved, StringComparison.Ordinal);
        Assert.Contains("E-mail settings saved.", keptPassword, StringComparison.Ordinal);
        Assert.Equal(new SmtpSettings("smtp.example.com", 465, "linkivi@example.com", "app-password", "Linkivi <linkivi@example.com>"), used);
    }

    [Fact]
    public async Task The_server_configuration_wins_and_the_console_only_shows_and_tests_it()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync(),
            ("Platform:SuperAdmin:Email", Team), ("Platform:SuperAdmin:Password", "horizon-2026"), ("Platform:SuperAdmin:Name", "Équipe Linkivi"),
            ("Email:Smtp:Host", "smtp.serveur.test"), ("Email:Smtp:UserName", "envoi"), ("Email:Smtp:Password", "secret-du-serveur"));
        var team = await host.SignedInClientAsync(Team);

        var shown = await PageAsync(team, Page);
        var save = await TextAsync(await PostAsync(team, Page, "email-settings", ("Input.Host", "smtp.example.com"), ("Input.Port", "587"),
            ("Input.From", "Linkivi <linkivi@example.com>"), ("Input.Action", "save")));
        var tested = await TextAsync(await PostAsync(team, Page, "email-settings", ("Input.To", Team), ("Input.Action", "test")));

        Assert.Contains("data-email-state=\"server\"", shown, StringComparison.Ordinal);
        Assert.Contains("smtp.serveur.test", shown, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-du-serveur", shown, StringComparison.Ordinal);
        Assert.DoesNotContain("data-email-save", shown, StringComparison.Ordinal);
        Assert.Contains("set on the server: change them there", save, StringComparison.Ordinal);
        Assert.Contains("Test e-mail kept on the server", tested, StringComparison.Ordinal);
        Assert.Equal("smtp.serveur.test", (await host.Service<EmailSettingsSource>().GetAsync(TestContext.Current.CancellationToken))?.Host);
    }

    private static AccountsHost TeamHost(string connectionString) => new(connectionString,
        ("Platform:SuperAdmin:Email", Team), ("Platform:SuperAdmin:Password", "horizon-2026"), ("Platform:SuperAdmin:Name", "Équipe Linkivi"));
}
