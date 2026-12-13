using System.Net;
using Linkivi.Canva;
using Linkivi.Playlists;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Canva.CanvaSteps;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Canva;

/// <summary>
/// The window of a Canva content (applications.md, rules 90 to 95; ADR 0037), with the fake Canva: pages chosen, « Mettre à jour depuis
/// Canva », « Modifié dans Canva », a design deleted, « Changer de design… », the account to reconnect on the home page, the uninstall.
/// </summary>
public class CanvaContentTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Pages_chosen_in_the_window_are_the_only_ones_the_screens_show()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);
        using var _ = await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-welcome");
        await FinishedAsync(host, horizon);
        var content = Assert.Single(await ItemsAsync(host, horizon, id)).Id;

        var window = await PageAsync(owner, $"/playlists/{id}?content={content}");
        var none = await TextAsync(await WindowAsync(owner, id, content, await VersionAsync(host, horizon, id), ("Pages", "some")));
        var tooLong = await TextAsync(await WindowAsync(owner, id, content, await VersionAsync(host, horizon, id), ("Seconds", "10:05")));
        using var saved = await WindowAsync(owner, id, content, await VersionAsync(host, horizon, id),
            ("Pages", "some"), ("Page", "1"), ("Page", "3"), ("Page", "9"), ("Seconds", "0:15"), ("Transition", "slide"), ("Name", "Accueil du jour"));
        var item = Assert.Single(await ItemsAsync(host, horizon, id));
        var settings = Applications.ReadCanva(item.Application, item.Settings)!;
        var row = await PageAsync(owner, $"/playlists/{id}");
        var (_, token) = await PairAsync(host, owner, "Accueil 1", zone, id);
        await PublishScreensAsync(owner);
        var shown = (await StateAsync(Device(host, token))).Images;

        Assert.Contains("Depuis Canva", window, StringComparison.Ordinal);
        Assert.Contains("Mettre à jour depuis Canva", window, StringComparison.Ordinal);
        Assert.Contains("Changer de design…", window, StringComparison.Ordinal);
        Assert.Contains("Toutes les pages", window, StringComparison.Ordinal);
        Assert.Equal(6, CountOf(window, "name=\"Page\""));
        Assert.Contains("Choisissez au moins une page.", none, StringComparison.Ordinal);
        Assert.Contains("Ce design durerait plus de 60 minutes.", tooLong, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{id}?done=Saved", saved.Headers.Location?.PathAndQuery);
        Assert.Equal((false, "1,3", 15, "slide", "Accueil du jour", 30), (settings.AllPages, string.Join(",", settings.Chosen), settings.SecondsPerPage, settings.Transition, settings.Name, item.DurationSeconds));
        Assert.Contains("2 pages sur 6", row, StringComparison.Ordinal);
        Assert.Equal(new[] { settings.Pages[0], settings.Pages[2] }.Select(p => p.ToString("D")), shown.Select(s => s.Url[^36..]));
        Assert.All(shown, s => Assert.Equal((15, "slide"), (s.DurationSeconds, s.Transition)));
    }

    [Fact]
    public async Task A_design_changed_in_Canva_is_flagged_and_its_update_replaces_the_pages_whose_old_ones_go()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);
        using var _ = await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-welcome");
        await FinishedAsync(host, horizon);
        var item = Assert.Single(await ItemsAsync(host, horizon, id));
        var before = Applications.ReadCanva(item.Application, item.Settings)!;
        await PublishAsync(host, horizon, id);
        host.Service<FakeCanvaDesigns>().Change("fake-welcome", FakeCanvaCatalog.Changed.AddDays(3));

        var changed = await PageAsync(owner, $"/playlists/{id}");
        var window = await PageAsync(owner, $"/playlists/{id}?content={item.Id}");
        using var update = await WindowAsync(owner, id, item.Id, await VersionAsync(host, horizon, id), ("act", "update"), ("Seconds", "0:10"));
        var exports = await FinishedAsync(host, horizon);
        var after = Applications.ReadCanva(Assert.Single(await ItemsAsync(host, horizon, id)).Application, Assert.Single(await ItemsAsync(host, horizon, id)).Settings)!;
        var kept = await InMediaAsync(host, horizon, db => db.Items.Where(i => before.Pages.Contains(i.Id)).CountAsync(Ct));
        await PublishAsync(host, horizon, id);
        await SettleAsync(host, horizon);
        using var tidy = await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-figures");
        await FinishedAsync(host, horizon);
        var swept = await InMediaAsync(host, horizon, db => db.Items.Where(i => before.Pages.Contains(i.Id)).CountAsync(Ct));
        var row = await PageAsync(owner, $"/playlists/{id}");

        Assert.Contains("Modifié dans Canva", changed, StringComparison.Ordinal);
        Assert.Contains("Modifié dans Canva le 4 déc.", window, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{id}?content={item.Id}", update.Headers.Location?.PathAndQuery);
        Assert.Equal(2, exports.Count(e => e.DesignId == "fake-welcome"));
        Assert.Equal((6, null, FakeCanvaCatalog.Changed.AddDays(3)), (after.Pages.Count, after.UpdateId, after.DesignUpdatedAt));
        Assert.Empty(after.Pages.Intersect(before.Pages));
        Assert.Equal(6, kept);
        Assert.Equal(0, swept);
        Assert.DoesNotContain("Modifié dans Canva", row, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, update.StatusCode);
    }

    [Fact]
    public async Task An_update_whose_export_fails_keeps_the_pages_and_the_window_says_so()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);
        using var _ = await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-welcome");
        await FinishedAsync(host, horizon);
        var item = Assert.Single(await ItemsAsync(host, horizon, id));
        var before = Applications.ReadCanva(item.Application, item.Settings)!;
        host.Service<FakeCanvaDesigns>().RefusesExports = true;

        using var update = await WindowAsync(owner, id, item.Id, await VersionAsync(host, horizon, id), ("act", "update"), ("Seconds", "0:10"));
        await FinishedAsync(host, horizon);
        var after = Applications.ReadCanva(item.Application, Assert.Single(await ItemsAsync(host, horizon, id)).Settings)!;
        var window = await PageAsync(owner, $"/playlists/{id}?content={item.Id}");
        var row = await PageAsync(owner, $"/playlists/{id}");

        Assert.Equal(before.Pages, after.Pages);
        Assert.NotNull(after.UpdateId);
        Assert.Contains("La mise à jour n’a pas abouti : Export refusé par Canva.", window, StringComparison.Ordinal);
        Assert.Contains("Export refusé par Canva", row, StringComparison.Ordinal);
        Assert.Equal(6, await InMediaAsync(host, horizon, db => db.Items.Where(i => before.Pages.Contains(i.Id)).CountAsync(Ct)));
    }

    [Fact]
    public async Task A_design_deleted_in_Canva_keeps_its_pages_and_another_design_takes_its_place_with_the_same_settings()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);
        using var _ = await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-welcome");
        await FinishedAsync(host, horizon);
        var item = Assert.Single(await ItemsAsync(host, horizon, id));
        host.Service<FakeCanvaDesigns>().Delete("fake-welcome");
        using var __ = await WindowAsync(owner, id, item.Id, await VersionAsync(host, horizon, id), ("Seconds", "0:20"), ("Transition", "none"));
        var before = Applications.ReadCanva(Assert.Single(await ItemsAsync(host, horizon, id)).Application, Assert.Single(await ItemsAsync(host, horizon, id)).Settings)!;

        var row = await PageAsync(owner, $"/playlists/{id}");
        var window = await PageAsync(owner, $"/playlists/{id}?content={item.Id}");
        var picker = await PageAsync(owner, $"/playlists/{id}?add=canva&content={item.Id}");
        await SettleAsync(host, horizon);
        using var changed = await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-week", $"&content={item.Id}");
        await FinishedAsync(host, horizon);
        var now = Assert.Single(await ItemsAsync(host, horizon, id));
        var after = Applications.ReadCanva(now.Application, now.Settings)!;
        var swept = await InMediaAsync(host, horizon, db => db.Items.Where(i => before.Pages.Contains(i.Id)).CountAsync(Ct));

        Assert.Contains("Supprimé dans Canva", row, StringComparison.Ordinal);
        Assert.Contains("Ce design n’est plus dans le compte Canva. Les 6 pages déjà exportées continuent de passer", window, StringComparison.Ordinal);
        Assert.DoesNotContain("data-canva-update", window, StringComparison.Ordinal);
        Assert.Contains("Utiliser ce design", picker, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{id}?content={item.Id}", changed.Headers.Location?.PathAndQuery);
        Assert.Equal((item.Id, "fake-week", 20, "none"), (now.Id, after.DesignId, after.SecondsPerPage, after.Transition));
        Assert.NotEmpty(after.Pages);
        Assert.Equal(0, swept);
    }

    [Fact]
    public async Task The_account_to_reconnect_is_on_the_home_page_of_the_owner_and_the_uninstall_counts_the_contents()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync("paul@horizon-sa.test", "Paul"), Linkivi.Organizations.Contracts.MemberRole.Editor);
        var owner = await host.SignedInClientAsync(Owner);
        var editor = await host.SignedInClientAsync("paul@horizon-sa.test");
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);
        using var _ = await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-welcome");
        await FinishedAsync(host, horizon);
        await PairAsync(host, owner, "Accueil 1", (await ZonesAsync(host, horizon))[0], id);
        var fine = await PageAsync(owner, "/");
        await InCanvaAsync(host, horizon, async db =>
        {
            await db.Accounts.ExecuteUpdateAsync(a => a.SetProperty(x => x.LostAt, DateTimeOffset.UtcNow), Ct);
            return 0;
        });

        var home = await PageAsync(owner, "/");
        var homeEditor = await PageAsync(editor, "/");
        var window = await PageAsync(owner, $"/playlists/{id}?content={Assert.Single(await ItemsAsync(host, horizon, id)).Id}");
        var uninstall = await PageAsync(owner, "/settings/apps?uninstall=canva");

        Assert.DoesNotContain("Compte Canva à reconnecter", fine, StringComparison.Ordinal);
        Assert.Contains("Compte Canva à reconnecter", home, StringComparison.Ordinal);
        Assert.Contains("href=\"/canva/connect\"", home, StringComparison.Ordinal);
        Assert.DoesNotContain("Compte Canva à reconnecter", homeEditor, StringComparison.Ordinal);
        Assert.Contains("la mise à jour attend", window, StringComparison.Ordinal);
        Assert.Contains("Canva est utilisée par 1 contenu dans 1 liste", uninstall, StringComparison.Ordinal);
    }

    [Fact]
    public async Task What_Canva_said_of_a_design_stays_in_its_company()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var other = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("lea@boreal.test", "Boréal"));
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);
        using var _ = await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-welcome");
        await FinishedAsync(host, horizon);
        await PageAsync(owner, $"/playlists/{id}");

        var mine = await InCanvaAsync(host, horizon, db => db.DesignChecks.CountAsync(Ct));
        var theirs = await InCanvaAsync(host, other, db => db.DesignChecks.CountAsync(Ct));

        Assert.Equal(1, mine);
        Assert.Equal(0, theirs);
    }

    /// <summary>« Enregistrer » (or the button given by « act ») in the window of a Canva content.</summary>
    private static Task<HttpResponseMessage> WindowAsync(HttpClient client, Guid playlist, Guid content, string version, params (string Key, string Value)[] fields) =>
        PostAsync(client, $"/playlists/{playlist}?content={content}", "canva-content",
            [("Input.Version", version), .. fields.Any(f => f.Key == "act") ? fields : [("act", "save"), .. fields]]);

    /// <summary>The pages attached long ago: a page attached in the last 30 minutes is never deleted (ADR 0037).</summary>
    private static Task<int> SettleAsync(Linkivi.Integration.Tests.Accounts.AccountsHost host, Guid organization) =>
        InMediaAsync(host, organization, db => db.Items.Where(i => i.Attached).ExecuteUpdateAsync(s => s.SetProperty(i => i.CreatedAt, i => i.CreatedAt.AddHours(-1)), Ct));

    private static int CountOf(string page, string text) => (page.Length - page.Replace(text, "", StringComparison.Ordinal).Length) / text.Length;
}
