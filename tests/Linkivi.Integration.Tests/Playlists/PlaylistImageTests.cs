using Linkivi.Integration.Tests.Accounts;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>The Image application (applications.md, rules 3, 5, 6, 8, 9, 11, 12 and parcours P1): its window, its settings and what the screens receive.</summary>
public class PlaylistImageTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task P1_an_image_is_set_to_fill_the_screen_zoom_and_show_for_a_period_under_its_own_name()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var facade = (await ImagesAsync(host, owner, horizon, "Façade"))[0];
        var id = await CreateAsync(owner, "Bienvenue");
        await AddAsync(owner, id, await VersionAsync(host, horizon, id), facade);
        var content = (await ItemsAsync(host, horizon, id)).Single().Id;

        var window = await PageAsync(owner, $"/playlists/{id}?content={content}");
        var refused = await TextAsync(await SettingsAsync(owner, id, content, await VersionAsync(host, horizon, id),
            ("Duration", "0:15"), ("Background", "color"), ("Color", "bleu"), ("Period", "on"), ("From", "31.12.2026"), ("To", "1.12.2026")));
        var afterRefusal = await ItemsAsync(host, horizon, id);
        var saved = await SettingsAsync(owner, id, content, await VersionAsync(host, horizon, id),
            ("Duration", "0:15"), ("Fit", "fill"), ("FocusX", "30"), ("FocusY", "60"), ("Motion", "zoom-in"), ("Period", "on"), ("From", "1.12.2026"), ("To", "31.12.2026"), ("Name", "Bienvenue au siège"));
        var page = await PageAsync(owner, $"/playlists/{id}?done=Saved");
        var (_, token) = await PairAsync(host, owner, "Accueil 1", zone, id);
        var shown = Assert.Single((await StateAsync(Device(host, token))).Images);

        Assert.Contains("name=\"Duration\" value=\"0:10\"", window, StringComparison.Ordinal);
        Assert.Contains("name=\"Fit\" value=\"whole\" checked", window, StringComparison.Ordinal);
        Assert.Contains("name=\"Background\" value=\"blur\" checked", window, StringComparison.Ordinal);
        Assert.Contains("name=\"Motion\" value=\"none\" checked", window, StringComparison.Ordinal);
        Assert.Contains("placeholder=\"Façade\"", window, StringComparison.Ordinal);
        Assert.Contains("Tapez un code couleur comme #0B1F3A.", refused, StringComparison.Ordinal);
        Assert.Contains("La date de fin vient avant la date de début.", refused, StringComparison.Ordinal);
        Assert.Contains("value=\"bleu\"", refused, StringComparison.Ordinal);
        Assert.Contains("value=\"0:15\"", refused, StringComparison.Ordinal);
        Assert.Equal(10, afterRefusal.Single().DurationSeconds);
        Assert.Equal($"/playlists/{id}?done=Saved", saved.Headers.Location?.PathAndQuery);
        Assert.Contains("Contenu enregistré.", page, StringComparison.Ordinal);
        Assert.Contains("Bienvenue au siège", page, StringComparison.Ordinal);
        Assert.Contains("Remplir", page, StringComparison.Ordinal);
        Assert.Contains("Zoom avant", page, StringComparison.Ordinal);
        Assert.Contains("1.12.2026 – 31.12.2026", page, StringComparison.Ordinal);
        Assert.Equal((15, "fill", 30, 60, "zoom-in"), (shown.DurationSeconds, shown.Fit, shown.FocusX, shown.FocusY, shown.Motion));
        Assert.Equal((new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)), (shown.From, shown.To));
    }

    [Fact]
    public async Task A_content_whose_settings_predate_them_shows_whole_over_a_blur_every_day()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var hall = (await ImagesAsync(host, owner, horizon, "Hall"))[0];
        var id = await CreateAsync(owner, "Bienvenue");
        await AddAsync(owner, id, await VersionAsync(host, horizon, id), hall);
        await InPlaylistsAsync(host, horizon, async db =>
        {
            var item = db.Items.Single();
            item.Settings = $$"""{"mediaId":"{{hall}}"}""";
            return await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        var (_, token) = await PairAsync(host, owner, "Accueil 1", zone, id);
        var shown = Assert.Single((await StateAsync(Device(host, token))).Images);

        Assert.Equal(("whole", "blur", 50, 50, "none", 0), (shown.Fit, shown.Background, shown.FocusX, shown.FocusY, shown.Motion, shown.Volume));
        Assert.Null(shown.From);
        Assert.Null(shown.To);
    }
}
