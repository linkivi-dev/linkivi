using System.Net;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Canva.CanvaSteps;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Canva;

/// <summary>
/// The tab « Canva » of the page Médias (medias.md, rules 17 to 23), with the fake Canva: the tabs only with Canva installed, the folders
/// and designs browsed without importing anything, the viewer, « Ajouter à une liste… », and « Copier dans la médiathèque ».
/// </summary>
public class CanvaMediaTabTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    private const string Viewer = "lucas@horizon-sa.test";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_tabs_show_once_Canva_is_installed_and_browsing_imports_nothing()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);

        var before = await PageAsync(owner, "/media");
        using var away = await owner.GetAsync(new Uri("/media/canva", UriKind.Relative), Ct);
        await ReadyAsync(owner);
        var library = await PageAsync(owner, "/media");
        var top = await PageAsync(owner, "/media/canva?folder=root");
        var inside = await PageAsync(owner, "/media/canva?folder=fake-folder-communication");
        var search = await PageAsync(owner, "/media/canva?q=Rapport");
        var media = await InMediaAsync(host, horizon, db => db.Items.IgnoreQueryFilters().CountAsync(Ct));

        Assert.DoesNotContain("media-sources", before, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, away.StatusCode);
        Assert.Equal("/media", Where(away));
        Assert.Contains("media-sources", library, StringComparison.Ordinal);
        Assert.Contains("href=\"/media/canva\"", library, StringComparison.Ordinal);
        Assert.DoesNotContain("Horizon SA · ", ExtractTabs(library), StringComparison.Ordinal);
        Assert.Contains("data-canva-folder=\"fake-folder-communication\"", top, StringComparison.Ordinal);
        Assert.Contains("data-canva-design=\"fake-figures\"", top, StringComparison.Ordinal);
        Assert.DoesNotContain("data-canva-design=\"fake-safety\"", top, StringComparison.Ordinal);
        Assert.Contains("data-canva-design=\"fake-safety\"", inside, StringComparison.Ordinal);
        Assert.Contains("Dans aucune liste", inside, StringComparison.Ordinal);
        Assert.Contains("data-canva-design=\"fake-report\"", search, StringComparison.Ordinal);
        Assert.Equal(0, media);
    }

    [Fact]
    public async Task A_viewer_sees_the_designs_and_their_lists_but_neither_adds_nor_copies()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Viewer, "Lucas"), MemberRole.Viewer);
        var owner = await host.SignedInClientAsync(Owner);
        var viewer = await host.SignedInClientAsync(Viewer);
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);
        using var added = await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-safety");
        await FinishedAsync(host, horizon);

        var tab = await PageAsync(viewer, "/media/canva?folder=fake-folder-communication");
        var opened = await PageAsync(viewer, "/media/canva?folder=fake-folder-communication&open=fake-safety");
        using var copied = await PostAsync(viewer, "/media/canva?open=fake-safety", "copy-canva");
        var exports = await FinishedAsync(host, horizon);

        Assert.Contains("Dans 1 liste", tab, StringComparison.Ordinal);
        Assert.Contains("Consignes de sécurité", opened, StringComparison.Ordinal);
        Assert.Contains($"href=\"/playlists/{id}\"", opened, StringComparison.Ordinal);
        Assert.Contains("https://www.canva.com/design/fake-safety/edit", opened, StringComparison.Ordinal);
        Assert.Contains("1 sur 2", opened, StringComparison.Ordinal);
        Assert.DoesNotContain("Ajouter à une liste", opened, StringComparison.Ordinal);
        Assert.DoesNotContain("copy-canva", opened, StringComparison.Ordinal);
        Assert.Single(exports);
    }

    [Fact]
    public async Task Add_to_a_list_puts_the_design_at_the_end_and_opens_its_preparation()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);

        var window = await PageAsync(owner, "/media/canva?addto=fake-welcome");
        var noMode = await TextAsync(await PostAsync(owner, "/media/canva?addto=fake-welcome", "add-canva-to", ("List", id.ToString())));
        using var done = await PostAsync(owner, "/media/canva?addto=fake-welcome", "add-canva-to", ("List", id.ToString()), ("Mode", "animated"));
        await FinishedAsync(host, horizon);
        var item = Assert.Single(await ItemsAsync(host, horizon, id));
        var settings = Applications.ReadCanva(item.Application, item.Settings)!;

        Assert.Contains("Ajouter « Bienvenue au Siège » à une liste", window, StringComparison.Ordinal);
        Assert.Contains(">Bienvenue</option>", window, StringComparison.Ordinal);
        Assert.Contains("Choisissez le type de contenu", noMode, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, done.StatusCode);
        Assert.Equal($"/playlists/{id}?prepare={item.Id}", Where(done));
        Assert.Equal("fake-welcome", settings.DesignId);
        Assert.True(settings.AnimatedShown);
    }

    [Fact]
    public async Task Copy_into_the_library_imports_an_image_per_page_that_no_longer_follows_Canva()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        await ReadyAsync(owner);

        using var copied = await PostAsync(owner, "/media/canva?open=fake-safety", "copy-canva");
        var exports = await FinishedAsync(host, horizon);
        var media = await InMediaAsync(host, horizon, db => db.Items.OrderBy(i => i.Name).ToListAsync(Ct));
        var said = await PageAsync(owner, Where(copied));

        Assert.Equal(HttpStatusCode.Redirect, copied.StatusCode);
        Assert.EndsWith("open=fake-safety", Where(copied), StringComparison.Ordinal);
        Assert.Contains("3 images dans la médiathèque", said, StringComparison.Ordinal);
        Assert.Contains("Voir les images", said, StringComparison.Ordinal);
        Assert.Equal(Linkivi.Canva.Contracts.CanvaExportState.Done, Assert.Single(exports).State);
        Assert.Equal(["Consignes de sécurité 1", "Consignes de sécurité 2", "Consignes de sécurité 3"], media.Select(m => m.Name));
        Assert.All(media, m => Assert.False(m.Attached));
    }

    /// <summary>Where a redirection goes, without the host.</summary>
    private static string Where(HttpResponseMessage response) =>
        response.Headers.Location is { IsAbsoluteUri: true } absolute ? absolute.PathAndQuery : response.Headers.Location?.OriginalString ?? "";

    /// <summary>The tabs of the page, to look for the name of the account in them only.</summary>
    private static string ExtractTabs(string page)
    {
        var start = page.IndexOf("media-sources", StringComparison.Ordinal);
        return page[start..page.IndexOf("</nav>", start, StringComparison.Ordinal)];
    }
}
