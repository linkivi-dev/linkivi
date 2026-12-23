using Linkivi.Integration.Tests.Accounts;
using Linkivi.Monitoring.Deploy;
using Linkivi.Monitoring.Health;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Monitoring;

/// <summary>« Mises à jour » of Console › État du serveur (administration.md, rules 36 to 38), with a fake server and fake versions.</summary>
public class DeployPageTests(PostgresFixture postgres)
{
    private const string Team = "equipe@linkivi.test";
    private const string Page = "/console/health";

    [Fact]
    public async Task The_server_is_deployed_with_its_own_password_and_the_version_that_was_shown()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);
        var commands = host.Service<FakeServerCommands>();
        var shown = host.Service<FakeReleaseSource>().Release!;

        var window = await PageAsync(team, $"{Page}?deploy=server");
        var wrong = await TextAsync(await PostAsync(team, $"{Page}?deploy=server", "health-deploy", ("Commit", shown.Commit), ("Password", "horizon-2026")));
        host.Service<FakeReleaseSource>().Release = shown with { Commit = new string('b', 40) };
        var right = await PostAsync(team, $"{Page}?deploy=server", "health-deploy", ("Commit", shown.Commit), ("Password", FakeServerCommands.Password));
        var progress = await PageAsync(team, $"{Page}?deploy=progress");
        var during = await PageAsync(team, Page);

        Assert.Contains("2 PR seront installées", window, StringComparison.Ordinal);
        Assert.Contains("Garder une zone repliée", window, StringComparison.Ordinal);
        Assert.Contains("Ce n'est pas le mot de passe de déploiement. Encore 4 essais.", wrong, StringComparison.Ordinal);
        Assert.Equal($"{Page}?deploy=progress", right.Headers.Location?.PathAndQuery);
        Assert.Equal([(ServerAction.Server, (string?)shown.Commit)], commands.Asked);
        Assert.Contains("data-progress=\"Running\"", progress, StringComparison.Ordinal);
        Assert.DoesNotContain($"{Page}?deploy=restart", during, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_the_installation_or_without_an_answer_the_buttons_do_nothing()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);

        host.Service<FakeReleaseSource>().Release = null;
        var unread = await PageAsync(team, Page);
        host.Service<FakeServerCommands>().Installed = false;
        var missing = await PageAsync(team, $"{Page}?deploy=restart");

        Assert.Contains("La liste des versions n'a pas pu être lue.", unread, StringComparison.Ordinal);
        Assert.DoesNotContain($"{Page}?deploy=server", unread, StringComparison.Ordinal);
        Assert.Contains($"{Page}?deploy=restart", unread, StringComparison.Ordinal);
        Assert.Contains("installer-commande.sh", missing, StringComparison.Ordinal);
        Assert.DoesNotContain("health-deploy", missing, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_version_put_back_is_told_by_e_mail_and_forgotten_after_a_day()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);
        var now = DateTimeOffset.UtcNow;
        var run = new ServerRun(ServerAction.Server, now.AddMinutes(-9), now.AddMinutes(-2), RunResult.PutBack, "retour", "== Vérification");
        host.Service<FakeServerCommands>().Run = run;

        await host.Service<HealthChecker>().CheckAsync(fresh: false, TestContext.Current.CancellationToken);
        await host.Service<HealthChecker>().CheckAsync(fresh: false, TestContext.Current.CancellationToken);
        var page = await PageAsync(team, Page);
        var window = await PageAsync(team, $"{Page}?deploy=progress");
        host.Service<FakeServerCommands>().Run = run with { EndedAt = now.AddDays(-2) };
        var later = await host.Service<HealthChecker>().CheckAsync(fresh: false, TestContext.Current.CancellationToken);

        Assert.Contains("la version précédente est remise", page, StringComparison.Ordinal);
        Assert.Contains("Copier le journal pour Claude", window, StringComparison.Ordinal);
        Assert.Contains("== Vérification", window, StringComparison.Ordinal);
        Assert.Single(host.Outbox.Sent, m => m.To == Team && m.Subject == "[Linkivi] Problème : déploiement");
        Assert.Equal(HealthLevel.Good, HealthRules.Level(HealthKey.Deployment, later));
    }

    private static AccountsHost TeamHost(string connectionString) => new(connectionString,
        ("Platform:SuperAdmin:Email", Team), ("Platform:SuperAdmin:Password", "horizon-2026"), ("Platform:SuperAdmin:Name", "Équipe Linkivi"),
        ("Platform:SuperAdmin:Language", "fr"));
}
