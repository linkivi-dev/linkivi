using System.Net;
using System.Net.Http.Json;
using Linkivi.Google;
using Linkivi.Google.Contracts;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Playlists;
using Linkivi.Screens.Player;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Google.GoogleSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Google;

/// <summary>The Google Sheets tables of a list and of the screens (applications.md, rule 128; ADR 0044), with the fake Google.</summary>
public class GoogleSheetsTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Sheets = Applications.GoogleSheets;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_spreadsheet_joins_the_list_with_its_first_tab_then_its_window_says_what_to_show()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host);
        var first = await TableAsync(host, horizon, list);

        var window = await PageAsync(owner, $"/playlists/{list}?content={content}");
        using var saved = await SaveAsync(host, owner, horizon, list, content, ("Tab", "12"), ("Look", "sheet"), ("Name", "Semaine 52"), ("Time", ""));
        var settings = await TableAsync(host, horizon, list);
        var page = await PageAsync(owner, $"/playlists/{list}");

        Assert.Equal(("fake-rooms", "Planning des salles", 0, "Aujourd’hui", 8, 15), (first.FileId, first.Title, first.Tab, first.TabName, first.Filled, first.TotalSeconds));
        Assert.Contains("https://docs.google.com/spreadsheets/d/fake-rooms/edit", window, StringComparison.Ordinal);
        Assert.Contains("Lu aujourd’hui à", window, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{list}?done=Saved", Where(saved));
        Assert.Equal((12, "Semaine", "sheet", "Semaine 52", false, 3, 45),
            (settings.Tab, settings.TabName, settings.Look, settings.NameShown, settings.ShowTime, settings.Pages, settings.TotalSeconds));
        Assert.Contains("3 pages", page, StringComparison.Ordinal);
        Assert.Contains("Comme la feuille", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_range_a_number_of_rows_or_a_duration_that_does_not_stand_is_refused_and_nothing_changes()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host);
        var before = await TableAsync(host, horizon, list);

        using var range = await SaveAsync(host, owner, horizon, list, content, ("Cells", "range"), ("Range", "le tableau"));
        using var rows = await SaveAsync(host, owner, horizon, list, content, ("Rows", "50"));
        using var tooLong = await SaveAsync(host, owner, horizon, list, content, ("Tab", "12"), ("Rows", "3"), ("Seconds", "30:00"));

        Assert.Contains("Écrivez une plage, par exemple A1:E20.", await TextAsync(range), StringComparison.Ordinal);
        Assert.Contains("Entre 3 et 20 lignes.", await TextAsync(rows), StringComparison.Ordinal);
        Assert.Contains("Ce tableau durerait plus de 60 minutes.", await TextAsync(tooLong), StringComparison.Ordinal);
        Assert.Equal(before, await TableAsync(host, horizon, list));
    }

    [Fact]
    public async Task New_values_reach_the_screen_without_Publier_while_a_setting_waits_for_it()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host);
        var player = await PlayerAsync(host, owner, horizon, list);
        var shown = await ShownAsync(player);
        var table = await ValuesAsync(player, shown.Url);
        var google = host.Service<FakeGoogleFiles>().Sheets;
        var reads = google.Reads;

        google.Write("fake-rooms", 0, 1, 2, "Point reporté");
        var soon = await ValuesAsync(player, shown.Url);
        var kept = google.Reads;
        await LaterReadAsync(host, horizon);
        var later = await ValuesAsync(player, shown.Url);
        using var _ = await SaveAsync(host, owner, horizon, list, content, ("Look", "light"));
        var unpublished = await ShownAsync(player);

        Assert.Equal(("Planning des salles", true, 10, 15, true, "dark"), (shown.Title, shown.Header, shown.RowsPerPage, shown.SecondsPerPage, shown.Time, shown.Look));
        Assert.Equal((8, "En cours", "#F2A81D"), (table.Rows.Count, table.Rows[1][4].Text, table.Rows[1][4].Back));
        Assert.Equal(("Point d’équipe", reads), (soon.Rows[1][2].Text, kept));
        Assert.Equal("Point reporté", later.Rows[1][2].Text);
        Assert.Equal("dark", unpublished.Look);
    }

    [Fact]
    public async Task The_last_values_stay_when_the_tab_is_gone_or_the_account_disconnected_and_the_list_says_it()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host);
        var player = await PlayerAsync(host, owner, horizon, list);
        var url = (await ShownAsync(player)).Url;
        await ValuesAsync(player, url);

        host.Service<FakeGoogleFiles>().Sheets.DeleteTab("fake-rooms", 0);
        await LaterReadAsync(host, horizon);
        var gone = await ValuesAsync(player, url);
        var page = await PageAsync(owner, $"/playlists/{list}");
        var window = await PageAsync(owner, $"/playlists/{list}?content={content}");
        using var off = await PostAsync(owner, "/settings/apps?disconnect=google", "google-disconnect");
        await LaterReadAsync(host, horizon);
        var disconnected = await ValuesAsync(player, url);

        Assert.Equal((8, 8), (gone.Rows.Count, disconnected.Rows.Count));
        Assert.Contains("Onglet supprimé ou masqué", page, StringComparison.Ordinal);
        Assert.Contains("Cet onglet a été supprimé ou masqué dans Google Sheets.", window, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_last_values_stay_while_Google_does_not_answer_and_once_the_file_is_deleted()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, _) = await PlacedAsync(host);
        var player = await PlayerAsync(host, owner, horizon, list);
        var url = (await ShownAsync(player)).Url;
        var google = host.Service<FakeGoogleFiles>();

        google.Down = true;
        await LaterReadAsync(host, horizon);
        var down = await ValuesAsync(player, url);
        var downPage = await PageAsync(owner, $"/playlists/{list}");
        google.Down = false;
        google.Delete("fake-rooms");
        await LaterReadAsync(host, horizon);
        var deleted = await ValuesAsync(player, url);
        var deletedPage = await PageAsync(owner, $"/playlists/{list}");

        Assert.Equal((8, 8), (down.Rows.Count, deleted.Rows.Count));
        Assert.Contains("Google n’a pas répondu", downPage, StringComparison.Ordinal);
        Assert.Contains("Supprimée de Google Drive", deletedPage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Screens_that_ask_together_read_the_sheet_once_and_the_window_follows_its_tabs()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host);
        var player = await PlayerAsync(host, owner, horizon, list);
        var url = (await ShownAsync(player)).Url;
        var google = host.Service<FakeGoogleFiles>().Sheets;
        await LaterReadAsync(host, horizon);
        var before = google.Reads;

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => ValuesAsync(player, url)));
        var reads = google.Reads - before;
        google.RenameTab("fake-rooms", 11, "Mercredi");
        await LaterReadAsync(host, horizon);
        var window = await PageAsync(owner, $"/playlists/{list}?content={content}");

        Assert.Equal(1, reads);
        Assert.Contains("Mercredi", window, StringComparison.Ordinal);
        Assert.DoesNotContain("Demain", window, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Another_file_that_would_last_more_than_an_hour_with_the_settings_is_refused()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host);
        using var saved = await SaveAsync(host, owner, horizon, list, content, ("Tab", "11"), ("Rows", "3"), ("Seconds", "30:00"));

        using var refused = await AddAsync(owner, list, await VersionAsync(host, horizon, list), "fake-rooms", $"&content={content}", Sheets);

        Assert.Contains("Ce tableau durerait plus de 60 minutes.", await TextAsync(refused), StringComparison.Ordinal);
        Assert.Equal(11, (await TableAsync(host, horizon, list)).Tab);
    }

    [Fact]
    public async Task A_screen_reads_the_tables_it_shows_and_a_company_the_files_it_chose_nothing_else()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, _) = await PlacedAsync(host);
        var player = await PlayerAsync(host, owner, horizon, list);
        var url = (await ShownAsync(player)).Url;
        var workshop = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("bruno@atelier.test", "Atelier Nord"));
        var other = await host.SignedInClientAsync("bruno@atelier.test");
        var hers = await CreateAsync(other, "Accueil");
        var stranger = await PlayerAsync(host, other, workshop, hers);
        var table = $"{IGoogleSheets.TablePath}?file=fake-rooms&tab=0&range=";

        using var notShown = await player.GetAsync(new Uri($"/api/player/v1/tables/{IGoogleSheets.KeyOf("fake-rooms", 11, null)}", UriKind.Relative), Ct);
        using var notHers = await stranger.GetAsync(new Uri(url, UriKind.Relative), Ct);
        using var mine = await owner.GetAsync(new Uri(table, UriKind.Relative), Ct);
        using var theirs = await other.GetAsync(new Uri(table, UriKind.Relative), Ct);
        using var anyone = await host.CreateClient().GetAsync(new Uri(table, UriKind.Relative), Ct);
        using var noToken = await host.CreateClient().GetAsync(new Uri(url, UriKind.Relative), Ct);

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (notShown.StatusCode, notHers.StatusCode));
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.NotFound), (mine.StatusCode, theirs.StatusCode));
        Assert.NotEqual(HttpStatusCode.OK, anyone.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);
    }

    [Fact]
    public async Task The_account_serves_both_applications_and_leaves_with_the_last_one()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, _, _) = await PlacedAsync(host);
        using var slides = await InstallAsync(owner);
        var both = await PageAsync(owner, "/settings/apps");
        using var one = await PostAsync(owner, "/settings/apps?uninstall=google-slides", "uninstall-app", ("app", "google-slides"));
        var kept = await InGoogleAsync(host, horizon, db => db.Accounts.CountAsync(Ct));
        var last = await PageAsync(owner, "/settings/apps?uninstall=google-sheets");
        using var two = await PostAsync(owner, "/settings/apps?uninstall=google-sheets", "uninstall-app", ("app", "google-sheets"));
        var left = await InGoogleAsync(host, horizon, db => db.Accounts.CountAsync(Ct));

        Assert.DoesNotContain("connect=google", Where(slides), StringComparison.Ordinal);
        Assert.Single(both.Split("data-google-account"), part => part.Contains("affichage@horizon-sa.example", StringComparison.Ordinal));
        Assert.Contains("Google Sheets est utilisée par 1 contenu dans 1 liste", last, StringComparison.Ordinal);
        Assert.Equal((1, 0), (kept, left));
    }

    /// <summary>« Planning des salles » in the list « Accueil » of Horizon SA.</summary>
    private static async Task<(HttpClient Owner, Guid Horizon, Guid List, Guid Content)> PlacedAsync(AccountsHost host)
    {
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var list = await CreateAsync(owner, "Accueil");
        using var installed = await InstallAsync(owner, Sheets);
        using var connected = await ConnectAsync(owner);
        using var picked = await PickForAsync(owner, Sheets, list, "fake-rooms");
        using var added = await AddAsync(owner, list, await VersionAsync(host, horizon, list), "fake-rooms", app: Sheets);
        var content = Assert.Single(await ItemsAsync(host, horizon, list)).Id;
        Assert.Equal($"/playlists/{list}?content={content}", Where(added));
        return (owner, horizon, list, content);
    }

    private static async Task<GoogleSheetsSettings> TableAsync(AccountsHost host, Guid organization, Guid list)
    {
        var item = Assert.Single(await ItemsAsync(host, organization, list));
        return Applications.ReadGoogleSheets(item.Application, item.Settings)!;
    }

    /// <summary>« Enregistrer » in the window of the content, with the settings of a new one but for <paramref name="changed"/>.</summary>
    private static async Task<HttpResponseMessage> SaveAsync(AccountsHost host, HttpClient client, Guid organization, Guid list, Guid content, params (string Key, string Value)[] changed)
    {
        (string Key, string Value)[] all = [("Tab", "0"), ("Cells", "all"), ("Header", "on"), ("Look", "dark"), ("Rows", "10"), ("Seconds", "0:15"), ("Time", "on")];
        return await PostAsync(client, $"/playlists/{list}?content={content}", "google-sheet",
            [("Input.Version", await VersionAsync(host, organization, list)), ("act", "save"), .. all.Where(f => changed.All(c => c.Key != f.Key)), .. changed]);
    }

    private static async Task<string> TextAsync(HttpResponseMessage response) => WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(Ct));

    /// <summary>A screen that shows the list, as published now.</summary>
    private static async Task<HttpClient> PlayerAsync(AccountsHost host, HttpClient client, Guid organization, Guid list)
    {
        var (_, token) = await PairAsync(host, client, "Accueil 1", (await ZonesAsync(host, organization))[0], list);
        using var published = await PublishScreensAsync(client);
        return Device(host, token);
    }

    private static async Task<PlayerTableShow> ShownAsync(HttpClient player) =>
        Assert.Single((await StateAsync(player)).Images).Table!;

    private static async Task<PlayerTable> ValuesAsync(HttpClient player, string url) => (await player.GetFromJsonAsync<PlayerTable>(new Uri(url, UriKind.Relative), Ct))!;

    /// <summary>As 10 minutes after the last reading.</summary>
    private static Task<int> LaterReadAsync(AccountsHost host, Guid organization) =>
        InGoogleAsync(host, organization, db => db.Tables.ExecuteUpdateAsync(s => s.SetProperty(t => t.AttemptedAt, DateTimeOffset.UnixEpoch), Ct));
}
