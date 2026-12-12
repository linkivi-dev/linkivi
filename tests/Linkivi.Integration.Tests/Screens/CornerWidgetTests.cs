using Linkivi.Integration.Tests.Accounts;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>
/// The QR code and the countdown (applications.md, rules 78 to 83): base widgets of every offer, Free included, in a corner only, their
/// settings checked when the screen is saved and given to the player at « Publier ».
/// </summary>
public class CornerWidgetTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task On_Free_the_QR_code_goes_in_a_corner_the_countdown_also_in_a_band_and_both_reach_the_screen()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync(), ("Plans:NewAccounts", "Free"));
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (hall, token) = await PairAsync(host, owner, "Hall", zone);

        await SwitchAsync(owner, "QrCode");
        await SwitchAsync(owner, "Countdown");
        var list = await PageAsync(owner, "/settings/widgets");
        var badLink = await TextAsync(await SaveAsync(host, owner, horizon, hall, zone,
            [.. Qr(("Address", "horizon-sa.ch"))]));
        var noDate = await TextAsync(await SaveAsync(host, owner, horizon, hall, zone,
            [.. Qr(("Address", "https://horizon-sa.ch/visite")), .. Countdown(("Text", "Ouverture du Siège"))]));
        var band = await TextAsync(await SaveAsync(host, owner, horizon, hall, zone,
            [.. Qr(("Address", "https://horizon-sa.ch/visite"), ("Place", "BandTop"))]));
        var saved = await SaveAsync(host, owner, horizon, hall, zone,
            [.. Qr(("Address", "https://horizon-sa.ch/visite"), ("Text", "Scannez-moi")),
             .. Countdown(("Text", "Ouverture du Siège"), ("At", "2027-03-01T09:00"), ("Display", "days"), ("After", "text"), ("Done", "C'est aujourd'hui !"), ("Place", "BandBottom"), ("Align", "center"))]);
        var window = await PageAsync(owner, $"/screens?open={hall}");
        await PublishScreensAsync(owner);
        var widgets = (await StateAsync(Device(host, token))).Widgets!;

        Assert.Contains("Actifs · 2", list, StringComparison.Ordinal);
        Assert.Contains("Lien du QR code à corriger", badLink, StringComparison.Ordinal);
        Assert.Contains("Choisissez la date et l’heure du compte à rebours", noDate, StringComparison.Ordinal);
        Assert.Contains("ne convient pas", band, StringComparison.Ordinal);
        Assert.Equal("/screens?done=SavedPending", saved.Headers.Location?.PathAndQuery);
        Assert.Contains("Coins seulement", window, StringComparison.Ordinal);
        var countdown = Assert.Single(widgets, w => w.Kind == "countdown");
        var qr = Assert.Single(widgets, w => w.Kind == "qrcode");
        Assert.Equal(("band-bottom", "center", "Ouverture du Siège", "2027-03-01T09:00", "days", "text", "C'est aujourd'hui !"),
            (countdown.Place, countdown.Align, countdown.Text, countdown.At, countdown.Display, countdown.After, countdown.Done));
        Assert.Equal(("top-right", "https://horizon-sa.ch/visite", "Scannez-moi", (string?)null), (qr.Place, qr.Link, qr.Text, qr.At));
    }

    [Fact]
    public async Task Too_long_texts_are_refused_and_the_text_after_the_date_goes_only_with_Afficher_un_texte()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (hall, token) = await PairAsync(host, owner, "Hall", zone);
        await SwitchAsync(owner, "QrCode");
        await SwitchAsync(owner, "Countdown");
        const string link = "https://horizon-sa.ch/visite";
        const string at = "2027-03-01T09:00";

        string[] refused =
        [
            await TextAsync(await SaveAsync(host, owner, horizon, hall, zone, [.. Qr(("Address", link), ("Text", new string('a', 31)))])),
            await TextAsync(await SaveAsync(host, owner, horizon, hall, zone, [.. Qr(("Address", "https://horizon-sa.ch/" + new string('a', 480)))])),
            await TextAsync(await SaveAsync(host, owner, horizon, hall, zone, [.. Countdown(("Text", new string('a', 31)), ("At", at))])),
            await TextAsync(await SaveAsync(host, owner, horizon, hall, zone, [.. Countdown(("At", at), ("After", "text"), ("Done", new string('a', 41)))])),
        ];
        var saved = await SaveAsync(host, owner, horizon, hall, zone, [.. Countdown(("At", at), ("After", "hide"), ("Done", "C'est aujourd'hui !"))]);
        await PublishScreensAsync(owner);
        var countdown = Assert.Single((await StateAsync(Device(host, token))).Widgets!);

        Assert.Contains("trop long", refused[0], StringComparison.Ordinal);
        Assert.Contains("Lien du QR code à corriger", refused[1], StringComparison.Ordinal);
        Assert.All(refused[2..], text => Assert.Contains("trop long", text, StringComparison.Ordinal));
        Assert.Equal("/screens?done=SavedPending", saved.Headers.Location?.PathAndQuery);
        Assert.Equal(("countdown", "hide", (string?)null), (countdown.Kind, countdown.After, countdown.Done));
    }

    [Fact]
    public async Task The_page_of_the_widgets_has_no_Logo_and_no_Bientot()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);

        await SwitchAsync(owner, "Countdown");
        var list = await PageAsync(owner, "/settings/widgets");

        Assert.Contains("Actifs · 1", list, StringComparison.Ordinal);
        Assert.Contains("Inactifs · 5", list, StringComparison.Ordinal);
        Assert.DoesNotContain("Logo", list, StringComparison.Ordinal);
        Assert.DoesNotContain("Bientôt", list, StringComparison.Ordinal);
        Assert.True(list.IndexOf("Compte à rebours", StringComparison.Ordinal) < list.IndexOf("Inactifs", StringComparison.Ordinal));
    }

    private static Task<HttpResponseMessage> SwitchAsync(HttpClient client, string kind) =>
        PostAsync(client, "/settings/widgets", "widget-switch", ("act", $"{kind}:on"));

    private static (string Key, string Value)[] Qr(params (string Key, string Value)[] more) => Widget("QrCode", "TopRight", more);

    private static (string Key, string Value)[] Countdown(params (string Key, string Value)[] more) => Widget("Countdown", "TopLeft", more);

    private static (string Key, string Value)[] Widget(string kind, string place, (string Key, string Value)[] more) =>
        [("Input.W.Shown", kind), ($"Input.W.{kind}.On", "true"), .. more.Any(m => m.Key == "Place") ? [] : new[] { ($"Input.W.{kind}.Place", place) },
         .. more.Select(m => ($"Input.W.{kind}.{m.Key}", m.Value))];

    private static async Task<HttpResponseMessage> SaveAsync(AccountsHost host, HttpClient client, Guid organization, Guid screen, Guid zone, (string Key, string Value)[] widget)
    {
        var name = await InScreensAsync(host, organization, db => db.Screens.Where(s => s.Id == screen).Select(s => s.Name).SingleAsync(TestContext.Current.CancellationToken));
        return await ScreenSteps.SaveAsync(client, screen, await ScreenVersionAsync(host, organization, screen), name, zone, null, widget);
    }
}
