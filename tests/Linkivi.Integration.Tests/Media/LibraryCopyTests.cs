using System.Net;
using Linkivi.Canva;
using Linkivi.Google;
using Linkivi.Immich;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Integration.Tests.Canva;
using Linkivi.Integration.Tests.Google;
using Linkivi.Media;
using Linkivi.Modularity;
using Linkivi.Organizations.Billing;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Immich.ImmichAccountTests;
using static Linkivi.Integration.Tests.Media.LibraryCopySteps;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OfferLimitSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Media;

/// <summary>
/// « Copier dans la médiathèque » followed to its end (medias.md, rule 26): in the viewer, in the library, and in the panel of the person who
/// asked, on every page; stopped, failed and tried again; never seen by another company.
/// </summary>
public class LibraryCopyTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Editor = "lucas@horizon-sa.test";
    private const string Other = "lea@atlas.test";
    private const string Album = "/media/immich?album=00000001-0000-4000-8000-0000ffffffff";
    private const string Photo = Album + "&open=00000001-0000-4000-8000-000000000000";
    private const string Video = Album + "&open=00000001-0000-4000-8000-000000000003";
    private const string Tray = "class=\"copy-tray\"";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_copy_is_followed_in_the_viewer_the_library_and_the_panel_of_the_person_who_asked()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, owner) = await ReadyAsync(host);
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Editor, "Lucas"), MemberRole.Editor);
        await host.VerifiedAccountAsync(Other, "Atlas");
        var (editor, atlas) = (await host.SignedInClientAsync(Editor), await host.SignedInClientAsync(Other));
        var immich = host.Service<FakeImmichServer>();
        immich.Holds = true;

        using var asked = await PostAsync(owner, Photo, "copy-immich");
        using var other = await PostAsync(editor, Album + "&open=00000001-0000-4000-8000-000000000001", "copy-immich");
        var copy = await CopyAsync(owner, c => c.Percent is 49 or 50);
        var (viewer, album, library, lists) = (await PageAsync(owner, Photo), await PageAsync(owner, Album), await PageAsync(owner, "/media"), await PageAsync(owner, "/playlists"));
        var (seen, theirs) = (await PageAsync(editor, Photo), await PageAsync(editor, "/media"));
        using var notMine = await ActAsync(editor, $"{copy.Id}/cancel", "/media");
        using var stranger = await ActAsync(atlas, $"{copy.Id}/cancel", "/media");
        var (elsewhere, elsewhereCopies) = (await PageAsync(atlas, "/media"), await CopiesAsync(atlas));
        var kept = await CopiesAsync(owner);
        immich.Holds = false;
        await EndedAsync(owner);
        await EndedAsync(editor);
        var (done, after) = (await PageAsync(owner, Photo), await PageAsync(owner, "/playlists"));
        using var open = await owner.GetAsync(new Uri($"/media/copies/{copy.Id}/open", UriKind.Relative), Ct);
        var (closed, still) = (await PageAsync(owner, "/playlists"), await PageAsync(owner, Photo));
        var media = await InMediaAsync(host, horizon, db => db.Items.Where(m => m.Name == "IMG_1000").SingleAsync(Ct));

        Assert.Equal(HttpStatusCode.Redirect, asked.StatusCode);
        Assert.Equal(("Copying", "Copie…"), (copy.Step, copy.Label));
        Assert.Contains("Vous pouvez fermer cette fenêtre, la copie continue.", viewer, StringComparison.Ordinal);
        Assert.Contains($"action=\"/media/copies/{copy.Id}/cancel\"", viewer, StringComparison.Ordinal);
        Assert.DoesNotContain("data-copy-start", viewer, StringComparison.Ordinal);
        Assert.Contains("Copie en cours</span>", album, StringComparison.Ordinal);
        Assert.Contains($"data-copy-spot=\"card-{copy.Id}\"", library, StringComparison.Ordinal);
        Assert.Contains("Copie depuis Immich", library, StringComparison.Ordinal);
        Assert.Contains(Tray, lists, StringComparison.Ordinal);
        Assert.Contains("1 copie en cours", lists, StringComparison.Ordinal);
        Assert.Contains("data-state=\"busy\"", seen, StringComparison.Ordinal);
        Assert.DoesNotContain($"/media/copies/{copy.Id}/cancel", seen, StringComparison.Ordinal);
        Assert.Contains($"data-copy-spot=\"card-{copy.Id}\"", theirs, StringComparison.Ordinal);
        Assert.DoesNotContain("IMG_1000.jpg : ", theirs, StringComparison.Ordinal);
        Assert.DoesNotContain("IMG_1000", elsewhere, StringComparison.Ordinal);
        Assert.Empty(elsewhereCopies);
        Assert.Contains(kept, c => c.Id == copy.Id && c.Step == "Copying");
        Assert.Contains("data-state=\"done\"", done, StringComparison.Ordinal);
        Assert.Contains($"href=\"/media?open={media.Id}\"", done, StringComparison.Ordinal);
        Assert.Contains("Copier à nouveau", done, StringComparison.Ordinal);
        Assert.Contains("Copie terminée", after, StringComparison.Ordinal);
        Assert.Equal($"/media?open={media.Id}", open.Headers.Location?.OriginalString);
        Assert.DoesNotContain(Tray, closed, StringComparison.Ordinal);
        Assert.Contains("data-state=\"done\"", still, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_copy_asked_twice_is_made_once_and_cancelled_keeps_nothing()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, owner) = await ReadyAsync(host);
        host.Service<FakeImmichServer>().Holds = true;

        using var first = await PostAsync(owner, Photo, "copy-immich");
        using var waiting = await PostAsync(owner, Video, "copy-immich");
        var copy = await CopyAsync(owner, c => c.Percent is 49 or 50);
        using var again = await owner.PostAsync(new Uri(Photo, UriKind.Relative), new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["_handler"] = "copy-immich",
            ["__RequestVerificationToken"] = await AccountsHost.FormTokenAsync(owner, Photo),
        }), Ct);
        var both = await CopiesAsync(owner);
        using var second = await ActAsync(owner, $"{both.Single(c => c.Id != copy.Id).Id}/cancel", "/media");
        using var cancelled = await ActAsync(owner, $"{copy.Id}/cancel", Photo);
        var left = await CopiesAsync(owner);
        for (var tries = 0; tries < 100 && await RowsAsync(host, horizon) > 0; tries++)
        {
            await Task.Delay(50, Ct);
        }

        var viewer = await PageAsync(owner, Photo);

        Assert.Equal(2, both.Count);
        Assert.Equal(Photo, cancelled.Headers.Location?.OriginalString);
        Assert.Empty(left);
        Assert.Equal(0, await RowsAsync(host, horizon));
        Assert.Equal(0, await InMediaAsync(host, horizon, db => db.Items.IgnoreQueryFilters().CountAsync(Ct)));
        Assert.Contains("Copier la photo", viewer, StringComparison.Ordinal);
        Assert.DoesNotContain(Tray, viewer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_copy_that_fails_says_why_and_is_tried_again()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, owner) = await ReadyAsync(host);
        var immich = host.Service<FakeImmichServer>();
        await OnPlanAsync(host, horizon, Plan.Essential);
        await LimitsAsync(host, horizon, essential: new PlanLimits(500, 0, 20));

        immich.Cuts = true;
        using var cut = await PostAsync(owner, Photo, "copy-immich");
        await EndedAsync(owner);
        var (failed, elsewhere) = (await PageAsync(owner, Photo), await PageAsync(owner, "/playlists"));
        immich.Cuts = false;
        using var retried = await PostAsync(owner, Photo, "copy-immich");
        await EndedAsync(owner);
        var done = await PageAsync(owner, Photo);
        using var closed = await ActAsync(owner, "close", "/playlists");
        using var tooLong = await PostAsync(owner, Video, "copy-immich");
        await EndedAsync(owner);
        var refused = await PageAsync(owner, Video);

        Assert.Contains("Copie impossible", failed, StringComparison.Ordinal);
        Assert.Contains("Immich ne répond plus. Rien n’a été copié.", failed, StringComparison.Ordinal);
        Assert.Contains("Réessayer", failed, StringComparison.Ordinal);
        Assert.Contains("1 copie n’a pas abouti", elsewhere, StringComparison.Ordinal);
        Assert.Contains("data-state=\"done\"", done, StringComparison.Ordinal);
        Assert.Contains("Copie terminée", done, StringComparison.Ordinal);
        Assert.DoesNotContain("n’a pas abouti", done, StringComparison.Ordinal);
        Assert.Equal("/playlists", closed.Headers.Location?.OriginalString);
        Assert.Contains("Copie impossible", refused, StringComparison.Ordinal);
        Assert.Contains("Passer à Pro", refused, StringComparison.Ordinal);
        Assert.Equal(1, await InMediaAsync(host, horizon, db => db.Items.CountAsync(Ct)));
    }

    [Fact]
    public async Task A_video_is_ready_only_once_converted_and_its_conversion_goes_to_its_end()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, owner) = await ReadyAsync(host);

        using var asked = await PostAsync(owner, Video, "copy-immich");
        await EndedAsync(owner);
        var ready = await PageAsync(owner, Video);
        await InMediaAsync(host, horizon, db => db.Items.ExecuteUpdateAsync(s => s.SetProperty(m => m.State, MediaState.Converting).SetProperty(m => m.Progress, 37), Ct));
        var copy = Assert.Single(await CopiesAsync(owner));
        var converting = await PageAsync(owner, Video);
        using var late = await ActAsync(owner, $"{copy.Id}/cancel", "/media");
        var still = await InMediaAsync(host, horizon, db => db.Items.CountAsync(Ct));
        await InMediaAsync(host, horizon, db => db.Items.ExecuteDeleteAsync(Ct));
        var gone = await PageAsync(owner, Video);

        Assert.Contains("data-state=\"done\"", ready, StringComparison.Ordinal);
        Assert.Equal(("Converting", "Conversion…", 37), (copy.Step, copy.Label, copy.Percent));
        Assert.DoesNotContain("/cancel", converting, StringComparison.Ordinal);
        Assert.Equal(1, still);
        Assert.Contains("Copier la vidéo", gone, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cancelling_Canva_while_it_makes_the_pages_and_Google_halfway_keeps_nothing()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync(),
            ("Canva:ClientId", "fake-canva-client"), ("Canva:ClientSecret", "fake-canva-secret"),
            ("Google:ClientId", "4242-fake.apps.googleusercontent.com"), ("Google:ClientSecret", "fake-google-secret"));
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        await CanvaSteps.ReadyAsync(owner);
        using var installed = await GoogleSteps.InstallAsync(owner);
        using var connected = await GoogleSteps.ConnectAsync(owner);
        using var picked = await PostAsync(owner, "/media/google", "google-picked", ("FileIds", "fake-people"));
        host.Service<FakeCanvaDesigns>().Holds = true;
        host.Service<FakeGoogleFiles>().HoldsAtSlide = 3;

        using var design = await PostAsync(owner, "/media/canva?open=fake-safety", "copy-canva");
        using var deck = await PostAsync(owner, "/media/google?open=fake-people", "copy-google");
        var pages = await CopyAsync(owner, c => c.Label == "Page 3 sur 4");
        var preparing = await CopyAsync(owner, c => c.Label == "Canva prépare les pages…");
        var brought = await InMediaAsync(host, horizon, db => db.Items.CountAsync(Ct));
        using var first = await ActAsync(owner, $"{pages.Id}/cancel", "/media");
        using var second = await ActAsync(owner, $"{preparing.Id}/cancel", "/media");
        for (var tries = 0; tries < 100 && await InMediaAsync(host, horizon, db => db.Items.CountAsync(Ct)) > 0; tries++)
        {
            await Task.Delay(50, Ct);
        }

        Assert.Equal(50, pages.Percent);
        Assert.Null(preparing.Percent);
        Assert.Equal(2, brought);
        Assert.Empty(await CopiesAsync(owner));
        Assert.Equal(0, await InMediaAsync(host, horizon, db => db.Items.CountAsync(Ct)));
        Assert.Contains("copy-google", await PageAsync(owner, "/media/google?open=fake-people"), StringComparison.Ordinal);
        Assert.Contains("copy-canva", await PageAsync(owner, "/media/canva?open=fake-safety"), StringComparison.Ordinal);
    }

    /// <summary>Horizon SA with its Immich server connected.</summary>
    private static async Task<(Guid Horizon, HttpClient Owner)> ReadyAsync(AccountsHost host)
    {
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        using var installed = await InstallAsync(owner);
        using var connected = await SubmitAsync(owner, "https://photos.horizon-sa.ch", "secret-key-Qx7d", "connect");
        return (horizon, owner);
    }

    private static async Task<int> RowsAsync(AccountsHost host, Guid organization)
    {
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        return await scope.ServiceProvider.GetRequiredService<ImmichDbContext>().LibraryCopies.CountAsync(Ct);
    }
}
