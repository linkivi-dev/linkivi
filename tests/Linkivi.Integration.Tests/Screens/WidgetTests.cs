using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Contracts;
using Linkivi.Screens.Widgets;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>The widgets of a company (applications.md, rules 19 to 31; ecrans.md, rules 49 to 51; players.md, rule 19).</summary>
public class WidgetTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";

    [Fact]
    public async Task A_clock_reaches_the_screens_at_Publier_with_the_time_zone_of_the_company()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var (_, token) = await PairAsync(host, owner, "Hall", (await ZonesAsync(host, horizon))[0]);
        var device = Device(host, token);
        var before = await StateAsync(device);

        var added = await AddAsync(owner, "clock", "Heure du hall", "BottomRight", ("Input.Face", "analog"), ("Input.Date", "long"), ("Input.Hour24", "false"));
        var waiting = await StateAsync(device);
        var screens = await PageAsync(owner, "/screens");
        var list = await PageAsync(owner, "/settings/widgets");
        await PublishScreensAsync(owner);
        var after = await StateAsync(device);

        Assert.StartsWith("/settings/widgets?done=added&name=Heure%20du%20hall", added.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.Equal(before.Revision, waiting.Revision);
        Assert.Null(waiting.Widgets);
        Assert.Contains("screen-pending", screens, StringComparison.Ordinal);
        Assert.Contains("Date et heure · à aiguilles, avec la date", list, StringComparison.Ordinal);
        Assert.Contains("Tous les écrans", list, StringComparison.Ordinal);
        Assert.NotEqual(before.Revision, after.Revision);
        var clock = Assert.Single(after.Widgets!);
        Assert.Equal(("clock", "bottom-right", "medium", "dark"), (clock.Kind, clock.Place, clock.Size, clock.Look));
        Assert.Equal(("analog", "long", false), (clock.Face, clock.Date, clock.Hour24));
        Assert.Null(clock.Text);
        Assert.False(string.IsNullOrEmpty(after.TimeZone));
    }

    [Fact]
    public async Task A_scrolling_text_takes_a_band_and_a_place_is_taken_once_on_the_same_screens()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var siege = await AddZoneAsync(host, horizon, "Siège");
        var owner = await host.SignedInClientAsync(Owner);

        var corner = await TextAsync(await AddAsync(owner, "ticker", "Infos", "BottomRight", ("Input.Text", "Bienvenue")));
        var empty = await TextAsync(await AddAsync(owner, "ticker", "Infos", "BandBottom", ("Input.Text", "  ")));
        var label = await TextAsync(await AddAsync(owner, "ticker", "Infos", "BandBottom", ("Input.Text", "Bienvenue"), ("Input.Label", new string('x', 21))));
        var ticker = await AddAsync(owner, "ticker", "Infos", "BandBottom", ("Input.Text", "  Bienvenue  \n\n Réunion à 14 h "), ("Input.Label", " Infos "), ("Input.Speed", "fast"));
        var second = await TextAsync(await AddAsync(owner, "message", "Accueil", "BandBottom", ("Input.Text", "Bonjour")));
        var long_ = await TextAsync(await AddAsync(owner, "message", "Accueil", "TopLeft", ("Input.Text", new string('x', 81))));
        var noZone = await TextAsync(await AddAsync(owner, "message", "Accueil", "TopLeft", ("Input.Text", "Bonjour"), ("Input.AllScreens", "false")));
        var inAccueil = await AddAsync(owner, "message", "Accueil", "TopLeft", ("Input.Text", "Bonjour"), ("Input.AllScreens", "false"), ("Input.Zones", accueil.ToString()));
        var inSiege = await AddAsync(owner, "message", "Siège", "TopLeft", ("Input.Text", "Bonjour"), ("Input.AllScreens", "false"), ("Input.Zones", siege.ToString()));
        var everywhere = await TextAsync(await AddAsync(owner, "clock", "Heure", "TopLeft"));

        Assert.Contains("Choisissez un bandeau pour un texte défilant.", corner, StringComparison.Ordinal);
        Assert.Contains("Écrivez le texte à afficher.", empty, StringComparison.Ordinal);
        Assert.Contains("L’étiquette fait 20 caractères au plus.", label, StringComparison.Ordinal);
        Assert.StartsWith("/settings/widgets?done=added", ticker.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.Contains("Un autre widget prend cette place sur ces écrans.", second, StringComparison.Ordinal);
        Assert.Contains("Le texte est trop long", long_, StringComparison.Ordinal);
        Assert.Contains("Choisissez au moins une zone.", noZone, StringComparison.Ordinal);
        Assert.StartsWith("/settings/widgets?done=added", inAccueil.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.StartsWith("/settings/widgets?done=added", inSiege.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.Contains("Un autre widget prend cette place sur ces écrans.", everywhere, StringComparison.Ordinal);
        var kept = await InScreensAsync(host, horizon, db => db.Widgets.SingleAsync(w => w.Kind == WidgetKind.Ticker, TestContext.Current.CancellationToken));
        Assert.Equal(new WidgetSettings(Text: "Bienvenue\n\nRéunion à 14 h", Label: "Infos", Speed: "fast"), kept.Settings with { Face = "digital", Date = "short" });
    }

    [Fact]
    public async Task A_widget_cut_on_one_screen_stays_on_the_others_and_a_zone_widget_stays_in_its_zone()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var siege = await AddZoneAsync(host, horizon, "Siège");
        var owner = await host.SignedInClientAsync(Owner);
        var (hall, hallToken) = await PairAsync(host, owner, "Hall", accueil);
        var (_, meetingToken) = await PairAsync(host, owner, "Salle de réunion", siege);
        await AddAsync(owner, "clock", "Heure", "BottomRight");
        await AddAsync(owner, "message", "Accueil", "TopLeft", ("Input.Text", "Bienvenue"), ("Input.AllScreens", "false"), ("Input.Zones", accueil.ToString()));
        var clock = await IdAsync(host, horizon, "Heure");
        var message = await IdAsync(host, horizon, "Accueil");
        await PublishScreensAsync(owner);
        var hallBefore = await StateAsync(Device(host, hallToken));
        var meetingBefore = await StateAsync(Device(host, meetingToken));
        var window = await PageAsync(owner, $"/screens?open={hall}");

        await SaveAsync(owner, hall, await ScreenVersionAsync(host, horizon, hall), "Hall", accueil, null,
            ("Input.WidgetShown", clock.ToString()), ("Input.WidgetShown", message.ToString()), ("Input.WidgetKept", message.ToString()));
        var pending = await PageAsync(owner, "/screens");
        await PublishScreensAsync(owner);
        var hallAfter = await StateAsync(Device(host, hallToken));
        var meetingAfter = await StateAsync(Device(host, meetingToken));
        var cutWindow = await PageAsync(owner, $"/screens?open={hall}");
        await SaveAsync(owner, hall, await ScreenVersionAsync(host, horizon, hall), "Hall", accueil, null,
            ("Input.WidgetShown", clock.ToString()), ("Input.WidgetKept", clock.ToString()), ("Input.WidgetShown", message.ToString()), ("Input.WidgetKept", message.ToString()));
        var cuts = await InScreensAsync(host, horizon, db => db.WidgetCuts.CountAsync(TestContext.Current.CancellationToken));

        Assert.Equal(["top-left", "bottom-right"], hallBefore.Widgets!.Select(w => w.Place));
        Assert.Equal(["bottom-right"], meetingBefore.Widgets!.Select(w => w.Place));
        Assert.Contains("« Heure » sur cet écran", window, StringComparison.Ordinal);
        Assert.Contains("« Accueil » sur cet écran", window, StringComparison.Ordinal);
        Assert.Contains("screen-pending", pending, StringComparison.Ordinal);
        Assert.Equal(["top-left"], hallAfter.Widgets!.Select(w => w.Place));
        Assert.Equal(meetingBefore.Revision, meetingAfter.Revision);
        Assert.Matches("name=\"Input.WidgetKept\" value=\"" + clock + "\"(?![^>]*checked)", cutWindow);
        Assert.Equal(0, cuts);
    }

    [Fact]
    public async Task Switched_off_a_widget_frees_its_place_and_cannot_come_back_while_another_takes_it()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var (_, token) = await PairAsync(host, owner, "Hall", (await ZonesAsync(host, horizon))[0]);
        await AddAsync(owner, "clock", "Heure", "BottomRight");
        var first = await IdAsync(host, horizon, "Heure");

        var off = await PostAsync(owner, "/settings/widgets", "widget-switch", ("act", $"off:{first}"));
        var other = await AddAsync(owner, "message", "Bonjour", "BottomRight", ("Input.Text", "Bonjour"));
        var on = await TextAsync(await PostAsync(owner, "/settings/widgets", "widget-switch", ("act", $"on:{first}")));
        await PublishScreensAsync(owner);
        var state = await StateAsync(Device(host, token));
        var deleted = await PostAsync(owner, $"/settings/widgets?delete={first}", "delete-widget");
        var gone = await PageAsync(owner, $"/settings/widgets?open={first}");

        Assert.Equal("/settings/widgets?done=off&name=Heure", off.Headers.Location?.PathAndQuery);
        Assert.StartsWith("/settings/widgets?done=added", other.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.Contains("Un autre widget prend cette place sur ces écrans.", on, StringComparison.Ordinal);
        Assert.Equal(["message"], state.Widgets!.Select(w => w.Kind));
        Assert.Equal("/settings/widgets?done=deleted&name=Heure", deleted.Headers.Location?.PathAndQuery);
        Assert.Contains("Ce widget n’existe plus.", gone, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_editor_sees_the_widgets_without_changing_them_and_another_company_never_sees_them()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Atlas"), MemberRole.Editor);
        var owner = await host.SignedInClientAsync(Owner);
        await AddAsync(owner, "clock", "Heure du hall", "BottomRight");
        var clock = await IdAsync(host, horizon, "Heure du hall");
        var editor = await host.SignedInClientAsync(Paul);
        const string Other = "marc@atlas-sa.test";
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Other, "Atlas SA"));
        var stranger = await host.SignedInClientAsync(Other);

        var seen = await PageAsync(editor, "/settings/widgets");
        await AddAsync(editor, "clock", "Heure de Paul", "TopLeft");
        await PostAsync(editor, "/settings/widgets", "widget-switch", ("act", $"off:{clock}"));
        var foreign = await PageAsync(stranger, "/settings/widgets");
        var opened = await PageAsync(stranger, $"/settings/widgets?open={clock}");

        Assert.Contains("Heure du hall", seen, StringComparison.Ordinal);
        Assert.DoesNotContain("Ajouter un widget", seen, StringComparison.Ordinal);
        Assert.DoesNotContain("app-switch", seen, StringComparison.Ordinal);
        var widgets = await InScreensAsync(host, horizon, db => db.Widgets.ToListAsync(TestContext.Current.CancellationToken));
        Assert.True(Assert.Single(widgets).On);
        Assert.DoesNotContain("Heure du hall", foreign, StringComparison.Ordinal);
        Assert.Contains("Aucun widget pour l’instant", foreign, StringComparison.Ordinal);
        Assert.Contains("Ce widget n’existe plus.", opened, StringComparison.Ordinal);
        Assert.Empty(await InScreensAsync(host, atlas, db => db.Widgets.ToListAsync(TestContext.Current.CancellationToken)));
    }

    private static Task<HttpResponseMessage> AddAsync(HttpClient client, string kind, string name, string place, params (string Key, string Value)[] more) =>
        PostAsync(client, $"/settings/widgets?new={kind}", "widget",
            [("Input.Version", "0"), ("Input.Name", name), ("Input.Place", place), ("Input.Size", "Medium"), ("Input.Look", "Dark"),
             .. more.Any(m => m.Key == "Input.AllScreens") ? [] : new[] { ("Input.AllScreens", "true") }, .. more]);

    private static Task<Guid> IdAsync(AccountsHost host, Guid organization, string name) =>
        InScreensAsync(host, organization, db => db.Widgets.Where(w => w.Name == name).Select(w => w.Id).SingleAsync(TestContext.Current.CancellationToken));
}
