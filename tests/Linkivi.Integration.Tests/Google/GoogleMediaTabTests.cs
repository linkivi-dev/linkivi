using System.Net;
using Linkivi.Google;
using Linkivi.Google.Contracts;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Google.GoogleSteps;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Google;

/// <summary>
/// The tab « Google » of the page Médias (medias.md, rule 25), with the fake Google: the files of the applications installed, their lists, the
/// viewer, « Ajouter à une liste… », « Copier dans la médiathèque » and « Retirer de Linkivi ».
/// </summary>
public class GoogleMediaTabTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Viewer = "lucas@horizon-sa.test";
    private const string Tab = "/media/google";
    private static readonly string[] Files = ["fake-people", "drive-front", "drive-plan"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_tab_shows_the_files_of_the_applications_installed_and_browsing_imports_nothing()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var before = await PageAsync(owner, "/media");
        using var away = await owner.GetAsync(new Uri(Tab, UriKind.Relative), Ct);
        await ReadyForAsync(owner);

        // A table is not taken while Google Sheets is not installed.
        var empty = await PageAsync(owner, Tab);
        using var picked = await PickInTabAsync(owner, [.. Files, "fake-rooms"]);
        var all = await PageAsync(owner, Where(picked));
        var decks = await PageAsync(owner, $"{Tab}?kind=slides");
        var search = await PageAsync(owner, $"{Tab}?q=facade");
        var media = await InMediaAsync(host, horizon, db => db.Items.IgnoreQueryFilters().CountAsync(Ct));

        Assert.Contains("À choisir ici : Google Slides (présentations), Google Drive (images, vidéos et PDF).", empty, StringComparison.Ordinal);
        Assert.Contains("installez aussi : Google Docs (documents), Google Sheets (tableaux).", empty, StringComparison.Ordinal);
        Assert.DoesNotContain("media-sources", before, StringComparison.Ordinal);
        Assert.Equal("/media", Where(away));
        Assert.Equal($"{Tab}?done=Chosen&refused=1", Where(picked));
        Assert.Contains("href=\"/media/google\"", await PageAsync(owner, "/media"), StringComparison.Ordinal);
        Assert.All(Files, f => Assert.Contains($"data-google-file=\"{f}\"", all, StringComparison.Ordinal));
        Assert.Contains("3 fichiers", all, StringComparison.Ordinal);
        Assert.Contains("1 fichier n’a pas été pris", all, StringComparison.Ordinal);
        Assert.Contains("kind=drive", all, StringComparison.Ordinal);
        Assert.DoesNotContain("kind=sheets", all, StringComparison.Ordinal);
        Assert.Contains("data-google-file=\"fake-people\"", decks, StringComparison.Ordinal);
        Assert.DoesNotContain("data-google-file=\"drive-front\"", decks, StringComparison.Ordinal);
        Assert.Contains("data-google-file=\"drive-front\"", search, StringComparison.Ordinal);
        Assert.DoesNotContain("data-google-file=\"fake-people\"", search, StringComparison.Ordinal);
        Assert.Equal(0, media);
    }

    [Fact]
    public async Task The_menu_offers_four_places_and_the_types_only_when_there_are_several()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        using var slides = await InstallAsync(owner, "google-slides");
        using var connected = await ConnectAsync(owner);

        var one = await PageAsync(owner, Tab);
        using var drive = await InstallAsync(owner, "google-drive");
        var several = await PageAsync(owner, Tab);
        using var off = await PostAsync(owner, "/settings/apps", "apps", ("app", "google-drive:off"));
        var turnedOff = await PageAsync(owner, Tab);

        Assert.All(["recent", "mine", "shared", "drives"], place => Assert.Contains($"data-google-pick=\"{place}\"", one, StringComparison.Ordinal));
        Assert.DoesNotContain("data-google-type", one, StringComparison.Ordinal);
        Assert.Contains("data-types=\"application/vnd.google-apps.presentation\"", one, StringComparison.Ordinal);
        Assert.Contains("data-google-type=\"application/vnd.google-apps.presentation\" data-name=\"présentations\"", several, StringComparison.Ordinal);
        Assert.Contains($"data-google-type=\"{IGoogleFiles.DriveTypes}\" data-name=\"images, vidéos, PDF\"", several, StringComparison.Ordinal);

        // Installed and turned off: not to install again.
        Assert.Contains("installez aussi : Google Docs (documents), Google Sheets (tableaux).", turnedOff, StringComparison.Ordinal);
        Assert.DoesNotContain("data-google-type", turnedOff, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Add_to_a_list_works_for_each_kind_of_file_and_the_card_then_names_the_list()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var list = await CreateAsync(owner, "Accueil");
        await ReadyForAsync(owner, "google-sheets", "google-docs");
        string[] files = ["fake-people", FakeGoogleDocs.All.First().Id, FakeGoogleSheets.All.First().Id, "drive-front"];
        using var picked = await PickInTabAsync(owner, files);

        var window = await PageAsync(owner, $"{Tab}?addto=drive-front");
        using var none = await PostAsync(owner, $"{Tab}?addto=drive-front", "add-google-to");
        var went = new List<string>();
        foreach (var file in files)
        {
            using var added = await PostAsync(owner, $"{Tab}?addto={file}", "add-google-to", ("List", list.ToString()));
            went.Add(Where(added));
        }

        await FinishedAsync(host, horizon);
        var items = await ItemsAsync(host, horizon, list);
        var tab = await PageAsync(owner, $"{Tab}?kind=drive");
        var viewer = await PageAsync(owner, $"{Tab}?open=drive-front");

        Assert.Contains("Ajouter « Façade.jpg » à une liste", window, StringComparison.Ordinal);
        Assert.Contains("Choisissez une liste.", await none.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal([Applications.GoogleSlides, Applications.GoogleDocs, Applications.GoogleSheets, Applications.GoogleDrive], items.Select(i => i.Application));
        Assert.Equal([$"/playlists/{list}?done=Added", $"/playlists/{list}?done=Added", $"/playlists/{list}?content={items[2].Id}", $"/playlists/{list}?done=Added"], went);
        Assert.Contains("Dans 1 liste", tab, StringComparison.Ordinal);
        Assert.Contains($"href=\"/playlists/{list}\"", viewer, StringComparison.Ordinal);
        Assert.Contains("les listes qui le montrent le gardent", viewer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Copy_into_the_library_makes_ordinary_media_named_after_the_file()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        await ReadyForAsync(owner);
        host.Service<FakeGoogleFiles>().Drive.Refused["drive-hall"] = true;
        using var picked = await PickInTabAsync(owner, [.. Files, "drive-visit", "drive-hall"]);

        var said = "";
        foreach (var file in new[] { "drive-front", "drive-plan", "fake-people", "drive-visit", "drive-hall" })
        {
            using var copied = await PostAsync(owner, $"{Tab}?open={file}", "copy-google");
            Assert.Equal($"{Tab}?open={file}", Where(copied));
            await FinishedAsync(host, horizon);
            said = file == "drive-front" ? await PageAsync(owner, Where(copied)) : said;
        }

        var media = await InMediaAsync(host, horizon, db => db.Items.OrderBy(i => i.Name).ToListAsync(Ct));
        var failed = await PageAsync(owner, $"{Tab}?open=drive-hall");

        Assert.Contains("data-state=\"done\"", said, StringComparison.Ordinal);
        Assert.Equal(
            "Façade, Nouveaux collègues 1, Nouveaux collègues 2, Nouveaux collègues 3, Nouveaux collègues 4, Plan d’accès 1, Plan d’accès 2, Visite des locaux",
            string.Join(", ", media.Select(m => m.Name).Order(StringComparer.Ordinal)));
        Assert.All(media, m => Assert.False(m.Attached));
        Assert.Contains("Linkivi ne peut pas copier ce fichier", failed, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_copy_into_the_library_cut_halfway_goes_on_without_importing_twice()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        await ReadyForAsync(owner);
        var google = host.Service<FakeGoogleFiles>();
        using var picked = await PickInTabAsync(owner, Files);

        google.DownAtSlide = 3;
        using var first = await PostAsync(owner, $"{Tab}?open=fake-people", "copy-google");
        await FinishedAsync(host, horizon);
        var cut = await InMediaAsync(host, horizon, db => db.Items.CountAsync(Ct));
        var said = await PageAsync(owner, $"{Tab}?open=fake-people");
        google.DownAtSlide = null;
        using var again = await PostAsync(owner, $"{Tab}?open=fake-people", "copy-google");
        await FinishedAsync(host, horizon);
        var names = await InMediaAsync(host, horizon, db => db.Items.OrderBy(i => i.Name).Select(i => i.Name).ToListAsync(Ct));

        Assert.Equal(2, cut);
        Assert.Contains("Copie interrompue", said, StringComparison.Ordinal);
        Assert.Contains("Google ne répond plus. Les 2 premières pages sont dans la médiathèque.", said, StringComparison.Ordinal);
        Assert.Contains("Reprendre", said, StringComparison.Ordinal);
        Assert.Equal("Nouveaux collègues 1, Nouveaux collègues 2, Nouveaux collègues 3, Nouveaux collègues 4", string.Join(", ", names));
    }

    [Fact]
    public async Task A_file_removed_leaves_Linkivi_but_not_its_lists_and_can_be_chosen_again()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var list = await CreateAsync(owner, "Accueil");
        await ReadyForAsync(owner);
        using var picked = await PickInTabAsync(owner, Files);
        using var added = await PostAsync(owner, $"{Tab}?addto=drive-front", "add-google-to", ("List", list.ToString()));
        await FinishedAsync(host, horizon);

        using var removed = await PostAsync(owner, $"{Tab}?open=drive-front", "remove-google");
        host.Service<FakeGoogleFiles>().Change("drive-front", FakeGoogleFiles.Changed.AddDays(3));
        await FollowAsync(host, horizon);
        var copies = await FinishedAsync(host, horizon);
        var tab = await PageAsync(owner, Where(removed));
        var picker = await PageAsync(owner, $"/playlists/{list}?add=google-drive");
        var gone = await PageAsync(owner, $"{Tab}?open=drive-front");
        var settings = await PageAsync(owner, "/settings/apps");
        using var again = await PickInTabAsync(owner, "drive-front");

        Assert.Equal($"{Tab}?done=Removed", Where(removed));
        Assert.DoesNotContain("data-google-file=\"drive-front\"", tab, StringComparison.Ordinal);
        Assert.Contains("data-google-file=\"drive-plan\"", tab, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"drive-front\"", picker, StringComparison.Ordinal);
        Assert.Contains("Ce fichier n’est plus dans Linkivi", gone, StringComparison.Ordinal);
        Assert.Contains("2 fichiers choisis", settings, StringComparison.Ordinal);

        // The list still follows it in Google.
        Assert.Equal(2, copies.Count);
        Assert.Single(await ItemsAsync(host, horizon, list));
        Assert.Contains("data-google-file=\"drive-front\"", await PageAsync(owner, Where(again)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_viewer_only_looks_and_another_company_sees_nothing()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Viewer, "Lucas"), MemberRole.Viewer);
        await host.VerifiedAccountAsync("bruno@atelier.test", "Atelier Nord");
        var owner = await host.SignedInClientAsync(Owner);
        var viewer = await host.SignedInClientAsync(Viewer);
        var other = await host.SignedInClientAsync("bruno@atelier.test");
        await ReadyForAsync(owner);
        await ReadyForAsync(other);
        using var picked = await PickInTabAsync(owner, Files);

        var opened = await PageAsync(viewer, $"{Tab}?open=drive-front");
        using var copied = await PostAsync(viewer, $"{Tab}?open=drive-front", "copy-google");
        using var removed = await PostAsync(viewer, $"{Tab}?open=drive-front", "remove-google");
        using var preview = await viewer.GetAsync(new Uri("/google/files/drive-front/thumbnail?large=true", UriKind.Relative), Ct);
        using var hidden = await other.GetAsync(new Uri("/google/files/drive-front/thumbnail?large=true", UriKind.Relative), Ct);
        using var theirs = await PostAsync(other, $"{Tab}?open=drive-front", "remove-google");

        Assert.Contains("https://drive.google.com/file/d/drive-front/view", opened, StringComparison.Ordinal);
        Assert.All(["Ajouter à une liste", "copy-google", "remove-google", "data-google-pick"], text => Assert.DoesNotContain(text, opened, StringComparison.Ordinal));
        Assert.Empty(await FinishedAsync(host, horizon));
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.NotFound), (preview.StatusCode, hidden.StatusCode));
        Assert.DoesNotContain("data-google-file", await PageAsync(other, Tab), StringComparison.Ordinal);
        Assert.Contains("data-google-file=\"drive-front\"", await PageAsync(owner, Tab), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://lh3.googleusercontent.com/a=s220", "https://lh3.googleusercontent.com/a=s1600")]
    [InlineData("https://lh3.googleusercontent.com/a=w200-h100", "https://lh3.googleusercontent.com/a=w200-h100")]
    [InlineData("https://lh3.googleusercontent.com/a", "https://lh3.googleusercontent.com/a")]
    public void The_viewer_asks_a_larger_thumbnail_when_the_address_gives_its_size(string address, string larger) =>
        Assert.Equal(larger, WebGoogleFiles.Larger(address));

    /// <summary>Google Slides, Google Drive and these applications installed, and the account connected.</summary>
    private static async Task ReadyForAsync(HttpClient client, params string[] applications)
    {
        foreach (var application in (string[])["google-slides", "google-drive", .. applications])
        {
            using var installed = await InstallAsync(client, application);
        }

        using var connected = await ConnectAsync(client);
    }

    private static Task<HttpResponseMessage> PickInTabAsync(HttpClient client, params string[] files) =>
        PostAsync(client, Tab, "google-picked", ("FileIds", string.Join(',', files)));
}
