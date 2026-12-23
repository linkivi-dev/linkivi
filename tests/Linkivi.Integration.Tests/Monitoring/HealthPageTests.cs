using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Media.Contracts;
using Linkivi.Media.Videos;
using Linkivi.Monitoring;
using Linkivi.Monitoring.Alerts;
using Linkivi.Monitoring.Health;
using Linkivi.Monitoring.Probes;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Monitoring;

/// <summary>Console › État du serveur (administration.md, rules 28 to 33), with the readings of the fake server.</summary>
public class HealthPageTests(PostgresFixture postgres)
{
    private const string Team = "equipe@linkivi.test";
    private const string Owner = "claire@horizon-sa.test";
    private const string Page = "/console/health";

    [Fact]
    public async Task Only_the_team_sees_the_page_and_the_outside_address_tells_nothing_more_than_good_or_not()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var team = await host.SignedInClientAsync(Team);
        var owner = await host.SignedInClientAsync(Owner);
        var fake = host.Service<FakeServerProbe>();

        var refused = await owner.GetAsync(new Uri(Page, UriKind.Relative), TestContext.Current.CancellationToken);
        await PostAsync(team, $"{Page}?copy=1", "health-copy", ("CopiedOn", DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)));
        var good = await PageAsync(team, Page);
        var outsideGood = await OutsideAsync(host);
        fake.Reading = fake.Reading with { Caddy = UnitState.Stopped, Disk = new DiskReading(84, 16) };
        await PostAsync(team, Page, "health", ("Do", "check"));
        var bad = await PageAsync(team, Page);
        var details = await PageAsync(team, $"{Page}?open=server");
        var elsewhere = await PageAsync(team, "/console/emails");
        var outsideBad = await OutsideAsync(host);

        Assert.NotEqual(HttpStatusCode.OK, refused.StatusCode);
        Assert.Contains("data-summary=\"good\"", good, StringComparison.Ordinal);
        Assert.DoesNotContain("data-health-count", good, StringComparison.Ordinal);
        Assert.Equal((HttpStatusCode.OK, "OK"), outsideGood);
        Assert.Contains("1 problème, 1 point à surveiller", bad, StringComparison.Ordinal);
        Assert.Contains("data-card=\"Server\" data-level=\"Problem\"", bad, StringComparison.Ordinal);
        Assert.Contains($"{Page}?open=server\">Voir la commande", bad, StringComparison.Ordinal);
        Assert.DoesNotContain("sudo systemctl restart caddy", bad, StringComparison.Ordinal);
        Assert.Contains("sudo systemctl restart caddy", details, StringComparison.Ordinal);
        Assert.Contains("Le disque est plein à 84 %", bad, StringComparison.Ordinal);
        Assert.Contains("data-health-count", elsewhere, StringComparison.Ordinal);
        Assert.Equal((HttpStatusCode.ServiceUnavailable, "Problem"), outsideBad);
    }

    [Fact]
    public async Task The_hours_are_those_of_the_reader()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);
        var fake = host.Service<FakeServerProbe>();
        var last = new DateTimeOffset(2026, 7, 14, 22, 30, 0, TimeSpan.Zero);
        fake.Reading = fake.Reading with { Backup = new BackupReading(new BackupSuccess(last, 1L << 20, 3, 3L << 20), new BackupTry(last, true)) };
        await PostAsync(team, Page, "health", ("Do", "check"));

        async Task<string> InAsync(string zone)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{Page}?open=backup");
            request.Headers.Add("Cookie", $"linkivi-zone={Uri.EscapeDataString(zone)}");
            return await TextAsync(await team.SendAsync(request, TestContext.Current.CancellationToken));
        }

        Assert.Contains("15 juillet 2026, 00:30", await InAsync("Europe/Zurich"), StringComparison.Ordinal);
        Assert.Contains("14 juillet 2026, 18:30", await InAsync("America/New_York"), StringComparison.Ordinal);
        Assert.Contains("data-health", await InAsync("../nowhere"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_failed_video_is_shown_without_its_name_and_starts_again_from_the_page()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var team = await host.SignedInClientAsync(Team);
        await ImportAsync(await host.SignedInClientAsync(Owner), ("Rachat confidentiel.mp4", FakeVideo("broken")));
        ConversionOverview read;
        do
        {
            await using var scope = host.Request();
            read = await scope.ServiceProvider.GetRequiredService<IVideoConversions>().ReadAsync(TestContext.Current.CancellationToken);
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
        while (read.Videos[0].State != ConversionState.Failed);
        await File.WriteAllBytesAsync(Assert.Single(Directory.GetFiles(Path.Combine(host.MediaRoot, ".work"))), FakeVideo(), TestContext.Current.CancellationToken);

        await PostAsync(team, Page, "health", ("Do", "check"));
        var shown = await PageAsync(team, $"{Page}?open=videos");
        var relaunched = await PostAsync(team, Page, "health", ("Do", $"relaunch:{read.Videos[0].Id}"));
        var again = await PostAsync(team, Page, "health", ("Do", $"relaunch:{Guid.NewGuid()}"));

        Assert.Contains("data-conversion=\"Failed\"", shown, StringComparison.Ordinal);
        Assert.Contains("Horizon SA", shown, StringComparison.Ordinal);
        Assert.DoesNotContain("Rachat confidentiel", shown, StringComparison.Ordinal);
        Assert.Equal($"{Page}?done=relaunched", relaunched.Headers.Location?.PathAndQuery);
        Assert.Equal($"{Page}?done=relaunch-late", again.Headers.Location?.PathAndQuery);
        Assert.Equal(Linkivi.Media.MediaState.Ready, (await ConvertedAsync(host, horizon, read.Videos[0].Id)).State);
    }

    [Fact]
    public async Task The_windows_cancel_a_conversion_clean_the_forgotten_files_and_note_a_copy()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var team = await host.SignedInClientAsync(Team);
        await ImportAsync(await host.SignedInClientAsync(Owner), ("Visite.mp4", FakeVideo("wait=300000")));
        while (host.Service<VideoQueue>().Running is null)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        var id = host.Service<VideoQueue>().Running!.Id;
        var forgotten = Path.Combine(host.MediaRoot, ".work", $"{Guid.NewGuid():N}.source");
        await File.WriteAllBytesAsync(forgotten, new byte[4096], TestContext.Current.CancellationToken);
        File.SetLastWriteTimeUtc(forgotten, DateTime.UtcNow.AddHours(-2));
        await PostAsync(team, Page, "health", ("Do", "check"));

        var cleaned = await PostAsync(team, $"{Page}?clean=1", "health-clean");
        var token = await AccountsHost.FormTokenAsync(team, Page);
        using var late = new FormUrlEncodedContent([new("_handler", "health-cancel"), new("__RequestVerificationToken", token)]);
        var cancelled = await PostAsync(team, $"{Page}?cancel={id}", "health-cancel");
        var tooLate = await team.PostAsync(new Uri($"{Page}?cancel={id}", UriKind.Relative), late, TestContext.Current.CancellationToken);
        var tomorrow = await TextAsync(await PostAsync(team, $"{Page}?copy=1", "health-copy", ("CopiedOn", "2999-01-01")));
        var page = await PageAsync(team, $"{Page}?open=videos");

        Assert.Equal($"{Page}?done=cleaned", cleaned.Headers.Location?.PathAndQuery);
        Assert.False(File.Exists(forgotten));
        Assert.Equal($"{Page}?done=cancelled", cancelled.Headers.Location?.PathAndQuery);
        Assert.Equal($"{Page}?done=cancel-late", tooLate.Headers.Location?.PathAndQuery);
        Assert.Contains("Choisissez aujourd'hui ou un jour passé.", tomorrow, StringComparison.Ordinal);
        Assert.Contains("data-conversion=\"Failed\"", page, StringComparison.Ordinal);
        Assert.Contains("Annulée ici.", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_alert_leaves_once_then_says_it_is_solved_only_for_what_is_turned_on()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);
        var fake = host.Service<FakeServerProbe>();
        var start = DateTimeOffset.UtcNow;
        var now = await host.Service<HealthChecker>().CheckAsync(fresh: false, TestContext.Current.CancellationToken);
        HealthSnapshot At(int minutes, int used, UnitState caddy = UnitState.Running) =>
            now with { At = start.AddMinutes(minutes), Server = fake.Reading with { Disk = new DiskReading(used, 100 - used), Caddy = caddy } };
        int Sent(string to) => host.Outbox.Sent.Count(m => m.To == to);

        await ReportAsync(host, At(1, 84));
        await ReportAsync(host, At(2, 85));
        var orange = Sent(Team);
        var first = host.Outbox.LastTo(Team);
        await ReportAsync(host, At(3, 91));
        var red = Sent(Team);
        await ReportAsync(host, At(4, 50));
        var tooEarly = Sent(Team);
        await ReportAsync(host, At(9, 50));
        var solved = host.Outbox.LastTo(Team);

        var invalid = await TextAsync(await PostAsync(team, $"{Page}?alerts=1", "health-alerts", ("Input.Recipients", "personne"), ("Input.Do", "save")));
        var tested = await TextAsync(await PostAsync(team, $"{Page}?alerts=1", "health-alerts", ("Input.Recipients", "garde@linkivi.test"), ("Input.Do", "test")));
        var test = host.Outbox.LastTo("garde@linkivi.test");
        var saved = await PostAsync(team, $"{Page}?alerts=1", "health-alerts", ("Input.Recipients", "garde@linkivi.test"), ("Input.Web", "true"), ("Input.Do", "save"));
        await ReportAsync(host, At(20, 95, UnitState.Stopped));

        Assert.Equal((1, 2, 2), (orange, red, tooEarly));
        Assert.Equal("[Linkivi] Problème : disque", first?.Subject);
        Assert.Contains("Le disque est plein à 84 %.", first?.TextBody, StringComparison.Ordinal);
        Assert.Equal("[Linkivi] Réglé : disque", solved?.Subject);
        Assert.Contains("Il a duré 2 minutes.", solved?.TextBody, StringComparison.Ordinal);
        Assert.Contains("Écrivez au moins une adresse valable", invalid, StringComparison.Ordinal);
        Assert.Contains("data-alert-tested", tested, StringComparison.Ordinal);
        Assert.Equal("[Linkivi] Alerte de test", test?.Subject);
        Assert.Equal($"{Page}?done=alerts", saved.Headers.Location?.PathAndQuery);
        Assert.Equal((3, 2), (Sent(Team), Sent("garde@linkivi.test")));
        Assert.Equal("[Linkivi] Problème : adresses HTTPS", host.Outbox.LastTo("garde@linkivi.test")?.Subject);
    }

    [Fact]
    public async Task A_database_that_refuses_to_write_does_not_stop_the_page_nor_the_alert()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var host = TeamHost(database);
        var team = await host.SignedInClientAsync(Team);
        var fake = host.Service<FakeServerProbe>();
        fake.Reading = fake.Reading with { Disk = new DiskReading(100, 0) };
        await using (var connection = new Npgsql.NpgsqlConnection(database))
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await using var refuse = new Npgsql.NpgsqlCommand(
                """
                CREATE FUNCTION monitoring.refuse() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'No space left on device'; END $$;
                CREATE TRIGGER refuse BEFORE INSERT ON monitoring.disk_days FOR EACH ROW EXECUTE FUNCTION monitoring.refuse();
                CREATE TRIGGER refuse BEFORE INSERT ON monitoring.problems FOR EACH ROW EXECUTE FUNCTION monitoring.refuse();
                """, connection);
            await refuse.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }

        var page = await PageAsync(team, Page);
        await host.Service<HealthChecker>().CheckAsync(fresh: false, TestContext.Current.CancellationToken);

        Assert.Contains("Le disque est plein à 100 %", page, StringComparison.Ordinal);
        Assert.Single(host.Outbox.Sent, m => m.To == Team && m.Subject == "[Linkivi] Problème : disque");
    }

    private static async Task ReportAsync(AccountsHost host, HealthSnapshot snapshot)
    {
        await using var scope = host.Request();
        await scope.ServiceProvider.GetRequiredService<AlertService>().ReportAsync(snapshot, TestContext.Current.CancellationToken);
    }

    private static async Task<(HttpStatusCode, string)> OutsideAsync(AccountsHost host)
    {
        var client = host.CreateClient();
        var response = await client.GetAsync(new Uri(MonitoringModule.OutsidePath, UriKind.Relative), TestContext.Current.CancellationToken);
        using var head = new HttpRequestMessage(HttpMethod.Head, MonitoringModule.OutsidePath);
        Assert.Equal(response.StatusCode, (await client.SendAsync(head, TestContext.Current.CancellationToken)).StatusCode);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    private static AccountsHost TeamHost(string connectionString) => new(connectionString,
        ("Platform:SuperAdmin:Email", Team), ("Platform:SuperAdmin:Password", "horizon-2026"), ("Platform:SuperAdmin:Name", "Équipe Linkivi"),
        ("Platform:SuperAdmin:Language", "fr"));
}
