using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Contracts;
using Linkivi.Screens.Widgets;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>Widgets turned on for the company, added and set screen by screen (applications.md, rules 19 to 32; ecrans.md, rules 49 to 51).</summary>
public class WidgetTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";

    [Fact]
    public async Task A_clock_turned_on_for_the_company_is_added_on_one_screen_and_reaches_it_at_Publier()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (hall, token) = await PairAsync(host, owner, "Hall", zone);
        var (_, otherToken) = await PairAsync(host, owner, "Accueil", zone);
        var empty = await PageAsync(owner, $"/screens?open={hall}");
        var before = await StateAsync(Device(host, token));

        var on = await SwitchAsync(owner, "Clock", "on");
        var offered = await PageAsync(owner, $"/screens?open={hall}");
        var saved = await SaveWidgetsAsync(host, owner, horizon, hall, zone,
            Widget("Clock", true, "BottomRight", ("Face", "analog"), ("Date", "long"), ("Hour24", "false"), ("Size", "Large")));
        var pending = await PageAsync(owner, "/screens");
        var list = await PageAsync(owner, "/settings/widgets");
        await PublishScreensAsync(owner);
        var after = await StateAsync(Device(host, token));
        var other = await StateAsync(Device(host, otherToken));

        Assert.Contains("Aucun widget activé", empty, StringComparison.Ordinal);
        Assert.Equal("/settings/widgets?done=on&kind=Clock", on.Headers.Location?.PathAndQuery);
        Assert.Contains("« Date et heure » sur cet écran", offered, StringComparison.Ordinal);
        Assert.Equal("/screens?done=SavedPending", saved.Headers.Location?.PathAndQuery);
        Assert.Contains("screen-pending", pending, StringComparison.Ordinal);
        Assert.Contains("Sur 1 écran sur 2", list, StringComparison.Ordinal);
        Assert.Null(before.Widgets);
        var clock = Assert.Single(after.Widgets!);
        Assert.Equal(("clock", "bottom-right", "large", "dark"), (clock.Kind, clock.Place, clock.Size, clock.Look));
        Assert.Equal(("analog", "long", false), (clock.Face, clock.Date, clock.Hour24));
        Assert.False(string.IsNullOrEmpty(after.TimeZone));
        Assert.Null(other.Widgets);
    }

    [Fact]
    public async Task The_settings_of_a_widget_are_checked_and_a_widget_switched_on_takes_the_first_free_place()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (hall, _) = await PairAsync(host, owner, "Hall", zone);
        foreach (var kind in new[] { "Clock", "Ticker", "Message" })
        {
            await SwitchAsync(owner, kind, "on");
        }

        var corner = await TextAsync(await SaveWidgetsAsync(host, owner, horizon, hall, zone, Widget("Ticker", true, "BottomRight", ("Text", "Bienvenue"))));
        var empty = await TextAsync(await SaveWidgetsAsync(host, owner, horizon, hall, zone, Widget("Ticker", true, "BandBottom", ("Text", "  "))));
        var label = await TextAsync(await SaveWidgetsAsync(host, owner, horizon, hall, zone, Widget("Ticker", true, "BandBottom", ("Text", "Bienvenue"), ("Label", new string('x', 21)))));
        var tooLong = await TextAsync(await SaveWidgetsAsync(host, owner, horizon, hall, zone, Widget("Message", true, "TopLeft", ("Text", new string('x', 81)))));
        await SaveWidgetsAsync(host, owner, horizon, hall, zone,
            Widget("Ticker", true, "BandBottom", ("Text", "  Bienvenue  \n\n Réunion à 14 h "), ("Label", " Infos "), ("Speed", "fast")),
            Widget("Message", true, "BottomRight", ("Text", "Bonjour")));
        var trimmed = await InScreensAsync(host, horizon, db => db.PlacedWidgets.SingleAsync(w => w.Kind == WidgetKind.Ticker, TestContext.Current.CancellationToken));
        var moved = await SaveWidgetsAsync(host, owner, horizon, hall, zone,
            Widget("Ticker", true, "BandBottom", ("Text", "Bienvenue")), Widget("Message", true, "BottomRight", ("Text", "Bonjour")), Widget("Clock", true, "BottomRight"));
        var clash = await TextAsync(await SaveWidgetsAsync(host, owner, horizon, hall, zone,
            Widget("Ticker", true, "BandBottom", ("Text", "Bienvenue")), Widget("Message", true, "TopLeft", ("Text", "Bonjour")), Widget("Clock", true, "TopLeft")));
        var rows = await InScreensAsync(host, horizon, db => db.PlacedWidgets.ToListAsync(TestContext.Current.CancellationToken));

        Assert.Contains("Cette place ne convient pas à ce widget.", corner, StringComparison.Ordinal);
        Assert.Contains("Un widget allumé a besoin de son texte", empty, StringComparison.Ordinal);
        Assert.Contains("L’étiquette du texte défilant a 20 caractères au plus.", label, StringComparison.Ordinal);
        Assert.Contains("Le texte d’un widget est trop long", tooLong, StringComparison.Ordinal);
        Assert.Equal("/screens?done=SavedPending", moved.Headers.Location?.PathAndQuery);
        Assert.Contains("Deux widgets sont à la même place", clash, StringComparison.Ordinal);
        Assert.Equal(new WidgetSettings(Text: "Bienvenue\n\nRéunion à 14 h", Label: "Infos", Speed: "fast"), trimmed.Settings);
        Assert.Equal(new WidgetSettings(Text: "Bienvenue", Label: "Infos", Speed: "fast"), rows.Single(r => r.Kind == WidgetKind.Ticker).Settings);
        Assert.Equal(WidgetPlace.BottomRight, rows.Single(r => r.Kind == WidgetKind.Message).Place);
        Assert.Equal(WidgetPlace.TopLeft, rows.Single(r => r.Kind == WidgetKind.Clock).Place);
        Assert.All(rows, r => Assert.True(r.On));
    }

    [Fact]
    public async Task A_clock_or_a_message_in_a_band_is_aligned_left_centre_or_right_and_the_player_gets_it_only_there()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (hall, token) = await PairAsync(host, owner, "Hall", zone);
        foreach (var kind in new[] { "Clock", "Message" })
        {
            await SwitchAsync(owner, kind, "on");
        }

        await SaveWidgetsAsync(host, owner, horizon, hall, zone,
            Widget("Clock", true, "BandTop", ("Align", "center")), Widget("Message", true, "BottomLeft", ("Text", "Bonjour"), ("Align", "right")));
        await PublishScreensAsync(owner);
        var first = await StateAsync(Device(host, token));
        await SaveWidgetsAsync(host, owner, horizon, hall, zone,
            Widget("Clock", true, "BandTop", ("Align", "diagonal")), Widget("Message", true, "BandBottom", ("Text", "Bonjour")));
        await PublishScreensAsync(owner);
        var second = await StateAsync(Device(host, token));
        var window = await PageAsync(owner, $"/screens?open={hall}");

        Assert.Equal([("clock", "center"), ("message", null)], first.Widgets!.Select(w => (w.Kind, w.Align)).OrderBy(w => w.Kind));
        Assert.Equal([("clock", "left"), ("message", "right")], second.Widgets!.Select(w => (w.Kind, w.Align)).OrderBy(w => w.Kind));
        Assert.Matches("wd-band wd-band-bottom wd-[a-z]+ wd-align-right", window);
        Assert.Contains("Alignement", window, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_widget_turned_off_for_the_company_leaves_its_screens_after_a_confirmation_and_keeps_its_settings()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (hall, token) = await PairAsync(host, owner, "Hall", zone);
        await SwitchAsync(owner, "Message", "on");
        await SwitchAsync(owner, "Ticker", "on");
        await SaveWidgetsAsync(host, owner, horizon, hall, zone, Widget("Message", true, "TopRight", ("Text", "Bonjour")), Widget("Ticker", false, "BandBottom"));

        var unused = await SwitchAsync(owner, "Ticker", "off");
        var asked = await SwitchAsync(owner, "Message", "off");
        var confirm = await PageAsync(owner, "/settings/widgets?off=Message");
        var off = await PostAsync(owner, "/settings/widgets?off=Message", "widget-off", ("kind", "Message"));
        await PublishScreensAsync(owner);
        var gone = await StateAsync(Device(host, token));
        await SwitchAsync(owner, "Message", "on");
        await PublishScreensAsync(owner);
        var back = await StateAsync(Device(host, token));

        Assert.Equal("/settings/widgets?done=off&kind=Ticker", unused.Headers.Location?.PathAndQuery);
        Assert.Equal("/settings/widgets?off=Message", asked.Headers.Location?.PathAndQuery);
        Assert.Contains("Il est sur 1 écran : Hall.", confirm, StringComparison.Ordinal);
        Assert.Equal("/settings/widgets?done=offUsed&kind=Message", off.Headers.Location?.PathAndQuery);
        Assert.Null(gone.Widgets);
        var message = Assert.Single(back.Widgets!);
        Assert.Equal(("top-right", "Bonjour"), (message.Place, message.Text));
    }

    [Fact]
    public async Task A_widget_is_copied_to_other_screens_except_where_its_place_is_taken()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (hall, _) = await PairAsync(host, owner, "Hall", zone);
        var (accueil, _) = await PairAsync(host, owner, "Accueil", zone);
        var (siege, _) = await PairAsync(host, owner, "Siège", zone);
        await SwitchAsync(owner, "Clock", "on");
        await SwitchAsync(owner, "Message", "on");
        await SaveWidgetsAsync(host, owner, horizon, siege, zone, Widget("Message", true, "TopLeft", ("Text", "Bonjour")));

        var saved = await SaveWidgetsAsync(host, owner, horizon, hall, zone, [("copy", "Clock")], Widget("Clock", true, "TopLeft", ("Size", "Small")));
        var choose = await PageAsync(owner, $"/screens?open={hall}&copy=Clock");
        var copied = await PostAsync(owner, $"/screens?open={hall}&copy=Clock", "copy-widget", ("Input.Targets", accueil.ToString()), ("Input.Targets", siege.ToString()));
        var rows = await InScreensAsync(host, horizon, db => db.PlacedWidgets.Where(w => w.Kind == WidgetKind.Clock).ToListAsync(TestContext.Current.CancellationToken));

        Assert.Equal($"/screens?open={hall}&copy=Clock", saved.Headers.Location?.PathAndQuery);
        Assert.Contains("Copier « Date et heure »", choose, StringComparison.Ordinal);
        Assert.DoesNotContain($"value=\"{hall}\"", choose, StringComparison.Ordinal);
        Assert.StartsWith("/screens?done=Copied&count=1&w=Clock&left=Si%C3%A8ge", copied.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.Equal(new Guid?[] { hall, accueil }.Order().ToArray(), rows.Select(r => r.ScreenId).Order().ToArray());
        Assert.All(rows, r => Assert.Equal((WidgetPlace.TopLeft, WidgetSize.Small), (r.Place, r.Size)));
    }

    [Fact]
    public async Task An_editor_sets_the_widgets_of_a_screen_without_turning_them_on_and_another_company_never_sees_them()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Atlas"), MemberRole.Editor);
        var owner = await host.SignedInClientAsync(Owner);
        var (hall, _) = await PairAsync(host, owner, "Hall", zone);
        await SwitchAsync(owner, "Clock", "on");
        var editor = await host.SignedInClientAsync(Paul);
        const string Other = "marc@atlas-sa.test";
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Other, "Atlas SA"));
        var stranger = await host.SignedInClientAsync(Other);

        var seen = await PageAsync(editor, "/settings/widgets");
        await SwitchAsync(editor, "Message", "on");
        var saved = await SaveWidgetsAsync(host, editor, horizon, hall, zone, Widget("Clock", true, "TopRight"), Widget("Message", true, "TopLeft", ("Text", "Bonjour")));
        var foreign = await PageAsync(stranger, "/settings/widgets");

        Assert.Contains("tag tag-ok", seen, StringComparison.Ordinal);
        Assert.DoesNotContain("app-switch", seen, StringComparison.Ordinal);
        Assert.Equal("/screens?done=SavedPending", saved.Headers.Location?.PathAndQuery);
        var rows = await InScreensAsync(host, horizon, db => db.PlacedWidgets.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(WidgetKind.Clock, Assert.Single(rows).Kind);
        Assert.Equal([WidgetKind.Clock], await InScreensAsync(host, horizon, db => db.EnabledWidgets.Select(e => e.Kind).ToListAsync(TestContext.Current.CancellationToken)));
        Assert.DoesNotContain("aria-checked=\"true\"", foreign, StringComparison.Ordinal);
        Assert.Empty(await InScreensAsync(host, atlas, db => db.PlacedWidgets.ToListAsync(TestContext.Current.CancellationToken)));
        Assert.Empty(await InScreensAsync(host, atlas, db => db.EnabledWidgets.ToListAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task The_widgets_set_before_go_onto_the_screens_they_aimed_at_and_their_kinds_are_turned_on()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var siege = await AddZoneAsync(host, horizon, "Siège");
        var owner = await host.SignedInClientAsync(Owner);
        var (hall, _) = await PairAsync(host, owner, "Hall", accueil);
        var (lobby, _) = await PairAsync(host, owner, "Lobby", accueil);
        var (meeting, _) = await PairAsync(host, owner, "Salle", siege);
        var cancel = TestContext.Current.CancellationToken;
        await using (var scope = host.Request())
        {
            var db = scope.ServiceProvider.GetRequiredService<Linkivi.Screens.ScreensDbContext>();
            var migrator = db.Database.GetService<IMigrator>();
            await migrator.MigrateAsync("20261203223441_AddWidgets", cancel);
            Guid clock = Guid.NewGuid(), message = Guid.NewGuid(), ticker = Guid.NewGuid(), off = Guid.NewGuid();
            const string Settings = "{\"Face\":\"digital\",\"Date\":\"short\",\"Hour24\":true,\"Text\":\"Bonjour\",\"Label\":\"\",\"Speed\":\"normal\"}";
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO screens.widgets (id, organization_id, kind, name, place, size, look, "on", all_screens, zone_ids, settings, created_at) VALUES
                ({clock}, {horizon}, 'Clock', 'Heure', 'BottomRight', 'Large', 'Dark', TRUE, TRUE, {Array.Empty<Guid>()}, {Settings}, '2026-12-01'),
                ({message}, {horizon}, 'Message', 'Accueil', 'BottomRight', 'Medium', 'Light', TRUE, FALSE, {new[] { accueil }}, {Settings}, '2026-12-02'),
                ({ticker}, {horizon}, 'Ticker', 'Infos', 'BandBottom', 'Medium', 'Dark', TRUE, FALSE, {new[] { siege }}, {Settings}, '2026-12-02'),
                ({off}, {horizon}, 'Message', 'Ancien', 'TopLeft', 'Medium', 'Dark', FALSE, TRUE, {Array.Empty<Guid>()}, {Settings}, '2026-11-30');
                INSERT INTO screens.widget_cuts (widget_id, screen_id, organization_id) VALUES ({clock}, {lobby}, {horizon});
                """, cancel);
            await migrator.MigrateAsync(cancellationToken: cancel);
        }

        var rows = await InScreensAsync(host, horizon, db => db.PlacedWidgets.ToListAsync(cancel));
        var enabled = await InScreensAsync(host, horizon, db => db.EnabledWidgets.Select(e => e.Kind).ToListAsync(cancel));

        string On(Guid screen) => string.Join(", ", rows.Where(r => r.ScreenId == screen).OrderBy(r => r.Kind).Select(r => $"{r.Kind} {r.Place}"));
        Assert.Equal("Clock BottomRight", On(hall));
        Assert.Equal("Message BottomRight", On(lobby));
        Assert.Equal("Clock BottomRight, Ticker BandBottom", On(meeting));
        Assert.Equal((WidgetSize.Large, "Bonjour"), rows.Where(r => r.Kind == WidgetKind.Clock).Select(r => (r.Size, r.Settings.Text)).First());
        Assert.Equal([WidgetKind.Clock, WidgetKind.Ticker, WidgetKind.Message], enabled.Order().ToArray());
    }

    private static Task<HttpResponseMessage> SwitchAsync(HttpClient client, string kind, string state) =>
        PostAsync(client, "/settings/widgets", "widget-switch", ("act", $"{kind}:{state}"));

    private static (string Key, string Value)[] Widget(string kind, bool on, string place, params (string Key, string Value)[] more) =>
        [("Input.W.Shown", kind), .. on ? new[] { ($"Input.W.{kind}.On", "true") } : [], ($"Input.W.{kind}.Place", place),
         .. more.Select(m => ($"Input.W.{kind}.{m.Key}", m.Value))];

    private static Task<HttpResponseMessage> SaveWidgetsAsync(
        AccountsHost host, HttpClient client, Guid organization, Guid screen, Guid zone, params (string Key, string Value)[][] widgets) =>
        SaveWidgetsAsync(host, client, organization, screen, zone, [], widgets);

    private static async Task<HttpResponseMessage> SaveWidgetsAsync(
        AccountsHost host, HttpClient client, Guid organization, Guid screen, Guid zone, (string Key, string Value)[] extra, params (string Key, string Value)[][] widgets)
    {
        var name = await InScreensAsync(host, organization, db => db.Screens.Where(s => s.Id == screen).Select(s => s.Name).SingleAsync(TestContext.Current.CancellationToken));
        return await SaveAsync(client, screen, await ScreenVersionAsync(host, organization, screen), name, zone, null, [.. widgets.SelectMany(w => w), .. extra]);
    }
}
