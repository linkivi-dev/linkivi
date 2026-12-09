using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Media;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Plans;

/// <summary>The limits of the Free offer, checked by the server (facturation.md, rules 1 to 5).</summary>
public class FreePlanTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    private async Task<(AccountsHost Host, Guid Organization, HttpClient Owner)> FreeAsync()
    {
        var host = new AccountsHost(await postgres.CreateDatabaseAsync(), ("Plans:NewAccounts", "Free"));
        var organization = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        return (host, organization, await host.SignedInClientAsync(Owner));
    }

    [Fact]
    public async Task A_new_account_starts_in_Free_unless_the_server_says_otherwise()
    {
        await using var free = new AccountsHost(await postgres.CreateDatabaseAsync(), ("Plans:NewAccounts", ""));
        await using var essential = new AccountsHost(await postgres.CreateDatabaseAsync());

        var freeOrganization = await OrganizationOfAsync(free, await free.VerifiedAccountAsync(Owner, "Horizon SA"));
        var essentialOrganization = await OrganizationOfAsync(essential, await essential.VerifiedAccountAsync(Owner, "Horizon SA"));

        Assert.Equal(Plan.Free, await InAsync(free, freeOrganization, db => db.Organizations.Select(o => o.Plan).SingleAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(Plan.Essential, await InAsync(essential, essentialOrganization, db => db.Organizations.Select(o => o.Plan).SingleAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task The_thirty_first_media_is_refused_and_the_page_shows_the_gauge()
    {
        var (host, horizon, owner) = await FreeAsync();
        await using var hosted = host;
        await ImportAsync(owner, Enumerable.Range(1, 20).Select(n => ($"Image {n}.png", Png(16, 10))).ToArray());
        await ImportAsync(owner, Enumerable.Range(21, 9).Select(n => ($"Image {n}.png", Png(16, 10))).ToArray());

        var page = await TextAsync(await ImportAsync(owner, ("Image 30.png", Png(16, 10)), ("Image 31.png", Png(16, 10))));
        var count = await InMediaAsync(host, horizon, db => db.Items.CountAsync(TestContext.Current.CancellationToken));
        var library = await PageAsync(owner, "/media");

        Assert.Equal(30, count);
        Assert.Contains("Nombre de médias de votre offre atteint", page, StringComparison.Ordinal);
        Assert.Contains("Offre Free", library, StringComparison.Ordinal);
        Assert.Contains("30 médias sur 30", library, StringComparison.Ordinal);
        Assert.Contains("Votre médiathèque est pleine.", library, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_image_that_would_go_past_150_MB_is_refused_and_a_retouched_copy_too()
    {
        var (host, horizon, owner) = await FreeAsync();
        await using var hosted = host;
        await ImportAsync(owner, ("Plan.png", Png(400, 300)));
        var plan = await InMediaAsync(host, horizon, db => db.Items.Select(i => i.Id).SingleAsync(TestContext.Current.CancellationToken));
        await InMediaAsync(host, horizon, db => db.Items.Where(i => i.Id == plan)
            .ExecuteUpdateAsync(set => set.SetProperty(i => i.Size, (150L * 1024 * 1024) - 100), TestContext.Current.CancellationToken));

        var page = await TextAsync(await ImportAsync(owner, ("Hall.png", Png(400, 300))));
        var copy = await PostAsync(owner, $"/media?retouch={plan}", "retouch-media", ("Edit.Action", "copy"), ("Edit.Turns", "1"));
        var library = await PageAsync(owner, "/media");

        Assert.Contains("Médiathèque pleine pour votre offre", page, StringComparison.Ordinal);
        Assert.Contains("Médiathèque pleine pour votre offre", await TextAsync(copy), StringComparison.Ordinal);
        Assert.Equal(1, await InMediaAsync(host, horizon, db => db.Items.CountAsync(TestContext.Current.CancellationToken)));
        Assert.Contains("plan-gauge-warn", library, StringComparison.Ordinal);
    }

    [Fact]
    public async Task One_screen_only_the_second_is_refused_with_its_reason()
    {
        var (host, horizon, owner) = await FreeAsync();
        await using var hosted = host;
        var zone = await InAsync(host, horizon, db => db.Zones.Select(z => z.Id).SingleAsync(TestContext.Current.CancellationToken));
        await PairAsync(host, owner, "Accueil", zone);

        var code = await RequestCodeAsync(host);
        var second = await ConnectAsync(owner, code.Code, "Siège", zone);
        var opened = await PageAsync(owner, "/screens?connect=true");

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Contains("Votre offre Free contient un écran, déjà connecté.", await TextAsync(second), StringComparison.Ordinal);
        Assert.Contains("Votre offre Free contient un écran, déjà connecté.", opened, StringComparison.Ordinal);
        Assert.Equal(1, await InScreensAsync(host, horizon, db => db.Screens.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task The_limits_are_counted_per_company()
    {
        var (host, horizon, owner) = await FreeAsync();
        await using var hosted = host;
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("paul@atlas.test", "Atlas"));
        var paul = await host.SignedInClientAsync("paul@atlas.test");
        await PairAsync(host, owner, "Accueil", await InAsync(host, horizon, db => db.Zones.Select(z => z.Id).SingleAsync(TestContext.Current.CancellationToken)));

        var (screen, _) = await PairAsync(host, paul, "Siège", await InAsync(host, atlas, db => db.Zones.Select(z => z.Id).SingleAsync(TestContext.Current.CancellationToken)));

        Assert.NotEqual(Guid.Empty, screen);
        Assert.Equal(1, await InScreensAsync(host, atlas, db => db.Screens.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task The_eleventh_playlist_is_refused()
    {
        var (host, horizon, owner) = await FreeAsync();
        await using var hosted = host;
        for (var n = 1; n <= 10; n++)
        {
            await Playlists.PlaylistSteps.CreateAsync(owner, $"Liste {n}");
        }

        var eleventh = await PostAsync(owner, "/playlists?new=true", "new-playlist", ("Input.Name", "Liste 11"));

        Assert.Null(eleventh.Headers.Location);
        Assert.Contains("Votre offre Free contient 10 listes.", await TextAsync(eleventh), StringComparison.Ordinal);
        Assert.Equal(10, await Playlists.PlaylistSteps.InPlaylistsAsync(host, horizon, db => db.Playlists.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task The_eleventh_composition_is_refused_saved_or_duplicated()
    {
        var (host, horizon, owner) = await FreeAsync();
        await using var hosted = host;
        Guid first = default;
        for (var n = 1; n <= 10; n++)
        {
            var (id, _) = await Playlists.CompositionSteps.CreatedAsync(owner, $"Page {n}", Playlists.CompositionSteps.Page());
            first = n == 1 ? id : first;
        }

        var saved = await Playlists.CompositionSteps.SaveAsync(owner, "new", 0, "Page 11", Playlists.CompositionSteps.Page());
        var duplicated = await PostAsync(owner, "/compositions", "composition-act", ("duplicate", first.ToString()));

        Assert.Equal(HttpStatusCode.Forbidden, saved.StatusCode);
        Assert.Contains("\"plan\"", await saved.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.Contains("Votre offre Free contient 10 compositions.", await TextAsync(duplicated), StringComparison.Ordinal);
        Assert.Equal(10, (await Playlists.CompositionSteps.LibraryAsync(host, horizon)).Count);
    }

    [Fact]
    public async Task Scenes_are_locked_and_hidden_from_the_playlists()
    {
        var (host, horizon, owner) = await FreeAsync();
        await using var hosted = host;
        var playlist = await Playlists.PlaylistSteps.CreateAsync(owner, "Accueil");

        var scenes = await PageAsync(owner, "/scenes");
        var list = await PageAsync(owner, $"/playlists/{playlist}");
        var created = await Screens.SceneSteps.CreateSceneAsync(owner, "Hall", "Halves");

        Assert.Contains("Les scènes viennent avec l'offre Essentiel", scenes, StringComparison.Ordinal);
        Assert.DoesNotContain("/scenes?new=true", scenes, StringComparison.Ordinal);
        Assert.Contains("Pas dans l'offre Free", scenes, StringComparison.Ordinal);
        Assert.DoesNotContain("data-app=\"scene\"", list, StringComparison.Ordinal);
        Assert.NotEqual(HttpStatusCode.Redirect, created.StatusCode);
        Assert.Equal(0, await InScreensAsync(host, horizon, db => db.Scenes.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task Essential_has_no_limit_and_no_gauge()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);

        var library = await PageAsync(owner, "/media");
        var scenes = await PageAsync(owner, "/scenes");

        Assert.DoesNotContain("data-plan-gauge", library, StringComparison.Ordinal);
        Assert.Contains("/scenes?new=true", scenes, StringComparison.Ordinal);
        Assert.DoesNotContain("data-scenes-locked", scenes, StringComparison.Ordinal);
    }
}

/// <summary>What the offer allows and when the pages warn (facturation.md, rules 2 and 4).</summary>
public class PlanLimitsTests
{
    [Fact]
    public void Free_holds_one_screen_150_MB_30_media_10_playlists_10_compositions_and_no_scene()
    {
        var free = PlanLimits.For(Plan.Free);

        Assert.Equal((1, 150L * 1024 * 1024, 30, 10, 10, false), (free.Screens, free.MediaBytes, free.MediaCount, free.Playlists, free.Compositions, free.Scenes));
    }

    [Theory]
    [InlineData(Plan.Essential)]
    [InlineData(Plan.Pro)]
    public void The_paid_offers_have_no_limit(Plan plan)
    {
        var limits = PlanLimits.For(plan);

        Assert.Equal((null, null, null, null, null, true), (limits.Screens, limits.MediaBytes, limits.MediaCount, limits.Playlists, limits.Compositions, limits.Scenes));
    }

    [Fact]
    public void A_media_is_refused_for_its_number_first_then_for_its_bytes()
    {
        var free = PlanLimits.Free;

        Assert.Equal(Linkivi.Media.Contracts.ImportRefusal.MediaLimit, new MediaUse(free, 30, 0).Refusal(1));
        Assert.Equal(Linkivi.Media.Contracts.ImportRefusal.LibraryFull, new MediaUse(free, 29, (150L * 1024 * 1024) - 10).Refusal(11));
        Assert.Null(new MediaUse(free, 29, (150L * 1024 * 1024) - 10).Refusal(10));
        Assert.Null(new MediaUse(free, 30, 0).Refusal(1, counted: false));
        Assert.Null(new MediaUse(PlanLimits.For(Plan.Essential), 5000, long.MaxValue / 2).Refusal(1));
    }

    [Theory]
    [InlineData(23, 0, false)]
    [InlineData(24, 0, true)]
    [InlineData(0, 120, true)]
    [InlineData(0, 119, false)]
    public void The_gauge_warns_from_80_percent(int media, int megabytes, bool warns) =>
        Assert.Equal(warns, new MediaUse(PlanLimits.Free, media, megabytes * 1024L * 1024).Warns);
}
