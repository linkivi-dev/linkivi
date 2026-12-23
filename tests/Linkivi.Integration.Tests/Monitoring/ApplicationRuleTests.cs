using Linkivi.Integrations.Contracts;
using Linkivi.Media.Contracts;
using Linkivi.Monitoring.Alerts;
using Linkivi.Monitoring.Application;
using Linkivi.Monitoring.Errors;
using Linkivi.Monitoring.Health;
using Linkivi.Monitoring.Probes;
using Linkivi.Notifications.Contracts;
using Linkivi.Screens.Contracts;

namespace Linkivi.Integration.Tests.Monitoring;

/// <summary>The lights of the application (administration.md, rule 34) and what an error may show (rule 35).</summary>
public class ApplicationRuleTests
{
    internal static ApplicationReading Quiet { get; } =
        new(new ScreenPulse(0, 0, 0, 0), new EmailPulse(0, 0, null, false), null, false, new Dictionary<OutsideService, ServiceCalls>());

    [Theory]
    [InlineData(6, 4, 1, HealthLevel.Good)]
    [InlineData(4, 4, 3, HealthLevel.Good)]
    [InlineData(100, 5, 3, HealthLevel.Good)]
    [InlineData(6, 5, 2, HealthLevel.Problem)]
    [InlineData(0, 12, 4, HealthLevel.Problem)]
    public void Only_many_screens_lost_at_several_clients_are_a_problem(int online, int lost, int clients, HealthLevel expected) =>
        Assert.Equal(expected, Level(HealthKey.Screens, Quiet with { Screens = new ScreenPulse(200, online, lost, clients) }));

    [Fact]
    public void The_emails_are_orange_when_one_failed_and_red_when_they_no_longer_leave()
    {
        HealthLevel Of(int failed, bool broken) => Level(HealthKey.Emails, Quiet with { Emails = new EmailPulse(10, failed, null, broken) });

        Assert.Equal((HealthLevel.Good, HealthLevel.Watch, HealthLevel.Problem), (Of(0, false), Of(1, false), Of(3, true)));
    }

    [Fact]
    public void A_lost_payment_notice_is_orange_and_a_silent_stripe_is_not_measured()
    {
        HealthLevel Of(PaymentNotices? read) => Level(HealthKey.Payments, Quiet with { Payments = read });

        Assert.Equal(
            (HealthLevel.Unknown, HealthLevel.Unknown, HealthLevel.Good, HealthLevel.Watch),
            (Of(null), Of(new(null, null)), Of(new(null, 0)), Of(new(null, 2))));
    }

    [Fact]
    public void An_outside_service_is_orange_after_three_calls_failed_in_a_row()
    {
        var clock = new MovedClock();
        using var calls = new CallWatch(clock);
        calls.WatchStore("https://s3.exemple.test");
        HealthLevel Of(HealthKey key) => Level(key, Quiet with { Calls = calls.Calls });

        calls.Note("api.canva.com", null);
        calls.Note("api.canva.com", "404");
        calls.Note("api.canva.com", "503");
        calls.Note("api.canva.com", "System.Threading.Tasks.TaskCanceledException", 0.2);
        calls.Note("api.canva.com", "System.Threading.Tasks.TaskCanceledException", 30);
        var two = Of(HealthKey.Canva);
        clock.Offset = TimeSpan.FromMinutes(5);
        calls.Note("api.canva.com", "429");
        calls.Note("medias.s3.exemple.test", null);
        calls.Note("notcanva.com", "500");

        Assert.Equal((HealthLevel.Good, HealthLevel.Watch), (two, Of(HealthKey.Canva)));
        Assert.True(clock.GetUtcNow() - calls.Calls[OutsideService.Canva].FailingSince > TimeSpan.FromMinutes(4));
        Assert.Equal((HealthLevel.Good, HealthLevel.Unknown), (Of(HealthKey.ObjectStorage), Of(HealthKey.Google)));
        calls.Note("api.canva.com", null);
        calls.WatchStore(null);
        Assert.Equal((HealthLevel.Good, HealthLevel.Unknown), (Of(HealthKey.Canva), Of(HealthKey.ObjectStorage)));
    }

    [Fact]
    public async Task The_real_calls_are_followed_without_any_change_to_the_clients()
    {
        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var address = $"http://localhost:{((System.Net.IPEndPoint)listener.LocalEndpoint).Port}/";
        listener.Stop();
        using var calls = new CallWatch(TimeProvider.System);
        calls.WatchStore(address);
        using var client = new HttpClient();

        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync(new Uri(address), TestContext.Current.CancellationToken));

        Assert.True(calls.Calls[OutsideService.ObjectStorage].Failures >= 1);
    }

    [Theory]
    [InlineData("Could not open 'Rachat confidentiel.mp4'", "Rachat")]
    [InlineData("Key (email)=(claire@horizon-sa.test) already exists", "claire")]
    [InlineData("Mail refused for claire@horizon-sa.test", "claire")]
    [InlineData("Password=azerty;Host=db", "azerty")]
    [InlineData("GET https://s3.exemple.test/medias/visite.mp4?sig=abc failed", "exemple")]
    [InlineData("No route to 10.20.30.40:5432", "10.20")]
    [InlineData("Denied: /var/lib/linkivi/media/visite.mp4", "visite")]
    [InlineData("Unknown 6f9619ff-8b86-d011-b42d-00c04fc964ff", "6f9619ff")]
    [InlineData("Can't open 'Rachat confidentiel'", "Rachat")]
    [InlineData("No screen 'Salle d'attente Dupont' here", "Dupont")]
    [InlineData("client_secret=abcdefgh", "abcdefgh")]
    [InlineData("Authorization: Bearer abcdefgh", "abcdefgh")]
    [InlineData("Password='my pass word';Host=db", "word'")]
    [InlineData("Bad token sk_live_51H8abcdEFGH", "51H8")]
    public void An_error_keeps_none_of_its_values(string message, string hidden) =>
        Assert.DoesNotContain(hidden, Redaction.Text(message), StringComparison.Ordinal);

    [Fact]
    public void An_error_keeps_what_finds_the_fault()
    {
        Assert.Equal("The e-mail {Subject} could not be sent.", Redaction.Text("The e-mail {Subject} could not be sent."));
        Assert.Contains("System.InvalidOperationException: Sequence contains no elements", Redaction.Detail(new InvalidOperationException("Sequence contains no elements")), StringComparison.Ordinal);
        Assert.Equal(Redaction.MessageMaxLength, Redaction.Text(new string('é', 900)).Length);
    }

    [Fact]
    public void Every_light_of_the_application_has_its_alert() =>
        Assert.All(
            [HealthKey.Screens, HealthKey.Emails, HealthKey.Payments, HealthKey.ObjectStorage, HealthKey.Canva, HealthKey.Google, HealthKey.Weather],
            key => Assert.Equal(AlertKind.Application, AlertRules.KindOf(key)));

    private static HealthLevel Level(HealthKey key, ApplicationReading application) => HealthRules.Level(key, new HealthSnapshot(
        DateTimeOffset.UtcNow, new ServerReading(), new DatabaseReading("19.0", 1, 100), application, new ConversionOverview([], 0, 0, 0, 0),
        new Dictionary<Guid, string>(), null, null));
}
