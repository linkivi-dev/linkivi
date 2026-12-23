using System.Net;
using Linkivi.Google;
using Linkivi.Google.Contracts;
using Linkivi.Playlists;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Google.GoogleSteps;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Google;

/// <summary>The presentations in a list (applications.md, rules 122 to 127), with the fake Google.</summary>
public class GoogleSlidesTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_presentation_picked_in_Google_joins_the_list_an_image_per_slide_without_the_skipped_one()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var list = await CreateAsync(owner, "Accueil");
        await ReadyAsync(owner, list, "fake-home", "fake-quarter");

        var window = await PageAsync(owner, $"/playlists/{list}?add=google-slides");
        using var added = await AddAsync(owner, list, await VersionAsync(host, horizon, list), "fake-home");
        var copy = Assert.Single(await FinishedAsync(host, horizon));
        var (_, settings) = await ContentAsync(host, horizon, list);
        var page = await PageAsync(owner, $"/playlists/{list}");
        var published = await DraftAsync(host, horizon, list);

        Assert.Contains("2 présentations", window, StringComparison.Ordinal);
        Assert.Contains("6 diapositives · modifiée le 1 déc.", window, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{list}?done=Added", Where(added));
        Assert.Equal((GoogleCopyState.Done, 6), (copy.State, copy.Slides.Count));
        Assert.Equal((6, 5, 50), (settings.Pages.Count, settings.PlayedCount, settings.TotalSeconds));
        Assert.Equal([5], settings.Skipped);
        Assert.Equal(settings.Pages.Where((_, i) => i != 4), published.Select(p => p.MediaId!.Value));
        Assert.All(published, p => Assert.Equal(("image", 10), (p.Application, p.DurationSeconds)));
        Assert.Contains("5 diapositives", page, StringComparison.Ordinal);
        Assert.Contains("Reprise de Google le ", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_window_keeps_the_slides_ticked_a_skipped_one_included_and_their_settings()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host, "fake-home");
        var window = await PageAsync(owner, $"/playlists/{list}?content={content}");

        using var none = await WindowAsync(owner, list, content, await VersionAsync(host, horizon, list), ("Pages", "some"), ("Seconds", "0:10"));
        using var saved = await WindowAsync(owner, list, content, await VersionAsync(host, horizon, list),
            ("Pages", "some"), ("Page", "1"), ("Page", "5"), ("Seconds", "0:20"), ("Transition", "slide"), ("TransitionSpeed", "fast"), ("Fit", "whole"), ("Name", "Accueil du Siège"));
        var (_, settings) = await ContentAsync(host, horizon, list);

        Assert.Contains("title=\"Diapositive ignorée dans Google Slides\"", window, StringComparison.Ordinal);
        Assert.Contains("5 sur 6", window, StringComparison.Ordinal);
        Assert.Contains("https://docs.google.com/presentation/d/fake-home/edit", window, StringComparison.Ordinal);
        Assert.Contains("Choisissez au moins une diapositive.", WebUtility.HtmlDecode(await none.Content.ReadAsStringAsync(Ct)), StringComparison.Ordinal);
        Assert.Equal($"/playlists/{list}?done=Saved", Where(saved));
        Assert.Equal([1, 5], settings.Chosen);
        Assert.Equal((2, 40, "slide", "fast", "Accueil du Siège"), (settings.Played.Count, settings.TotalSeconds, settings.Transition, settings.TransitionSpeed, settings.NameShown));
    }

    [Fact]
    public async Task Another_presentation_takes_the_place_of_the_first_and_keeps_the_settings()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host, "fake-home", "fake-people");
        using var _ = await WindowAsync(owner, list, content, await VersionAsync(host, horizon, list), ("Pages", "some"), ("Page", "2"), ("Seconds", "0:20"));

        using var changed = await AddAsync(owner, list, await VersionAsync(host, horizon, list), "fake-people", $"&content={content}");
        await FinishedAsync(host, horizon);
        var (id, settings) = await ContentAsync(host, horizon, list);

        Assert.Equal(HttpStatusCode.Redirect, changed.StatusCode);
        Assert.Equal(content, id);
        Assert.Equal(("fake-people", "Nouveaux collègues", 4, 20, true), (settings.FileId, settings.Title, settings.Played.Count, settings.SecondsPerPage, settings.AllPages));
    }

    [Fact]
    public async Task Too_many_slides_a_file_never_picked_and_a_file_unknown_to_Google_are_refused()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var list = await CreateAsync(owner, "Accueil");
        await ReadyAsync(owner, list, "fake-long");
        var version = await VersionAsync(host, horizon, list);

        using var unknown = await PickAsync(owner, list, "someone-elses", "fake-home");
        var told = await PageAsync(owner, Where(unknown));
        using var many = await AddAsync(owner, list, version, "fake-long");
        using var never = await AddAsync(owner, list, version, "fake-quarter");
        using var nothing = await PostAsync(owner, $"/playlists/{list}?add=google-slides", "add-google", ("Input.Version", version));

        Assert.Equal($"/playlists/{list}?add=google-slides&file=fake-home&refused=1", Where(unknown));
        Assert.Contains("1 fichier n’a pas pu être lu", told, StringComparison.Ordinal);
        Assert.Contains("plus de 100 diapositives", await TextAsync(many), StringComparison.Ordinal);
        Assert.Contains("Cette présentation a été supprimée de Google Drive", await TextAsync(never), StringComparison.Ordinal);
        Assert.Contains("Choisissez une présentation.", await TextAsync(nothing), StringComparison.Ordinal);
        Assert.Empty(await ItemsAsync(host, horizon, list));
        Assert.Empty(await FinishedAsync(host, horizon));
    }

    [Fact]
    public async Task Google_down_or_the_access_withdrawn_adds_nothing_and_says_so()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var list = await CreateAsync(owner, "Accueil");
        await ReadyAsync(owner, list, "fake-home");
        var version = await VersionAsync(host, horizon, list);

        host.Service<FakeGoogleFiles>().Down = true;
        using var down = await AddAsync(owner, list, version, "fake-home");
        host.Service<FakeGoogleFiles>().Down = false;
        host.Service<FakeGoogleProvider>().Lost = true;
        host.Service<GoogleTokenCache>().Forget(horizon);
        using var lost = await AddAsync(owner, list, version, "fake-home");
        await PairAsync(host, owner, "Écran accueil", await AddZoneAsync(host, horizon, "Siège"));
        var settings = await PageAsync(owner, "/settings/apps");
        var home = await PageAsync(owner, "/");

        Assert.Contains("Google ne répond pas. Rien n’a été ajouté", await TextAsync(down), StringComparison.Ordinal);
        Assert.Contains("Compte Google à reconnecter", await TextAsync(lost), StringComparison.Ordinal);
        Assert.Contains("data-google-lost", settings, StringComparison.Ordinal);
        Assert.Contains("data-todo=\"google\"", home, StringComparison.Ordinal);
        Assert.Empty(await ItemsAsync(host, horizon, list));
    }

    [Fact]
    public async Task A_failed_copy_is_told_in_the_list_and_removing_the_content_deletes_its_slides()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host, "fake-people");
        var (_, before) = await ContentAsync(host, horizon, list);
        host.Service<FakeGoogleFiles>().RefusesSlides = true;

        using var update = await WindowAsync(owner, list, content, await VersionAsync(host, horizon, list), ("act", "update"), ("Pages", "all"), ("Seconds", "0:10"));
        var copies = await FinishedAsync(host, horizon);
        var (_, kept) = await ContentAsync(host, horizon, list);
        var page = await PageAsync(owner, $"/playlists/{list}");
        using var shown = await owner.GetAsync(new Uri($"/media/{before.Pages[0]}", UriKind.Relative), Ct);
        await InMediaAsync(host, horizon, db => db.Items.ExecuteUpdateAsync(set => set.SetProperty(i => i.CreatedAt, DateTimeOffset.UnixEpoch), Ct));
        using var removed = await WindowAsync(owner, list, content, await VersionAsync(host, horizon, list), ("act", "remove"));
        using var gone = await owner.GetAsync(new Uri($"/media/{before.Pages[0]}", UriKind.Relative), Ct);

        Assert.Equal($"/playlists/{list}?content={content}", Where(update));
        Assert.Equal((GoogleCopyState.Failed, GoogleCopyProblem.Refused), (copies[^1].State, copies[^1].Problem));
        Assert.Equal(before.Pages, kept.Pages);
        Assert.Contains("Google a refusé de donner une diapositive", page, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, shown.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, removed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    private static async Task<(HttpClient Owner, Guid Horizon, Guid List, Guid Content)> PlacedAsync(Accounts.AccountsHost host, params string[] files)
    {
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var list = await CreateAsync(owner, "Accueil");
        await ReadyAsync(owner, list, files);
        using var _ = await AddAsync(owner, list, await VersionAsync(host, horizon, list), files[0]);
        await FinishedAsync(host, horizon);
        return (owner, horizon, list, (await ContentAsync(host, horizon, list)).Id);
    }

    private static async Task<string> TextAsync(HttpResponseMessage response) => WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(Ct));

    private static async Task<IReadOnlyList<PublishedContent>> DraftAsync(Accounts.AccountsHost host, Guid organization, Guid list)
    {
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<Linkivi.Modularity.CurrentOrganization>().Enter(organization);
        return await scope.ServiceProvider.GetRequiredService<PublishedPlaylists>().DraftAsync(list, Ct);
    }
}
