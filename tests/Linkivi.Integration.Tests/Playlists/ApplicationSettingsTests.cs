using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>Réglages > Applications and Widgets (applications.md, rules 15 to 19; ADR 0019).</summary>
public class ApplicationSettingsTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@horizon-sa.test";
    private const string Other = "lea@atlas.test";

    [Fact]
    public async Task An_unused_application_turns_off_at_once_and_leaves_the_playlist_column()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        var playlist = await CreateAsync(owner, "Accueil");

        var before = await PageAsync(owner, "/settings/apps");
        using var off = await PostAsync(owner, "/settings/apps", "apps", ("app", "video:off"));
        var after = await PageAsync(owner, "/settings/apps?done=off&app=video");
        var column = await PageAsync(owner, $"/playlists/{playlist}");

        Assert.Contains("Pas encore utilisée", before, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, off.StatusCode);
        Assert.Equal("/settings/apps?done=off&app=video", off.Headers.Location?.PathAndQuery);
        Assert.Contains("« Vidéo » est désactivée.", after, StringComparison.Ordinal);
        Assert.Contains("data-app=\"image\"", column, StringComparison.Ordinal);
        Assert.DoesNotContain("data-app=\"video\"", column, StringComparison.Ordinal);
        Assert.Contains("Gérer les applications", column, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_application_in_use_asks_first_then_keeps_its_contents_and_refuses_new_ones()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var playlist = await CreateAsync(owner, "Accueil");
        var images = await ImagesAsync(host, owner, horizon, "Sapin", "Neige");
        await AddAsync(owner, playlist, await VersionAsync(host, horizon, playlist), images[0]);

        using var ask = await PostAsync(owner, "/settings/apps", "apps", ("app", "image:off"));
        var confirm = await PageAsync(owner, "/settings/apps?disable=image");
        var stillOn = await PageAsync(owner, "/settings/apps");
        using var off = await PostAsync(owner, "/settings/apps?disable=image", "disable-app", ("app", "image"));
        using var refused = await AddAsync(owner, playlist, await VersionAsync(host, horizon, playlist), images[1]);
        var items = await ItemsAsync(host, horizon, playlist);

        Assert.Equal("/settings/apps?disable=image", ask.Headers.Location?.PathAndQuery);
        Assert.Contains("Désactiver « Image » ?", confirm, StringComparison.Ordinal);
        Assert.Contains("Le contenu déjà placé dans 1 liste continue de passer", confirm, StringComparison.Ordinal);
        Assert.Contains("Dans 1 contenu · 1 liste", stillOn, StringComparison.Ordinal);
        Assert.Contains("aria-checked=\"true\"", stillOn, StringComparison.Ordinal);
        Assert.Equal("/settings/apps?done=off&app=image", off.Headers.Location?.PathAndQuery);
        Assert.Equal([images[0]], items.Select(MediaOf));
    }

    [Fact]
    public async Task A_member_who_does_not_manage_sees_the_applications_but_cannot_switch_them()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Paul"), MemberRole.Editor);
        var paul = await host.SignedInClientAsync(Paul);
        var playlist = await CreateAsync(paul, "Accueil");

        var page = await PageAsync(paul, "/settings/apps");
        using var tried = await PostAsync(paul, "/settings/apps", "apps", ("app", "video:off"));
        var column = await PageAsync(paul, $"/playlists/{playlist}");

        Assert.Contains("Seuls le propriétaire et les administrateurs", page, StringComparison.Ordinal);
        Assert.DoesNotContain("role=\"switch\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Ajouter une application", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Membres", page, StringComparison.Ordinal);
        Assert.Contains("data-app=\"video\"", column, StringComparison.Ordinal);
        Assert.DoesNotContain("Gérer les applications", column, StringComparison.Ordinal);
        Assert.Equal(0, await DisabledCountAsync(host, horizon));
    }

    [Fact]
    public async Task Turning_an_application_off_in_one_company_leaves_the_other_untouched()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Other, "Atlas"));
        var owner = await host.SignedInClientAsync(Owner);
        var other = await host.SignedInClientAsync(Other);
        var playlist = await CreateAsync(other, "Façade");

        using var off = await PostAsync(owner, "/settings/apps", "apps", ("app", "video:off"));
        var column = await PageAsync(other, $"/playlists/{playlist}");

        Assert.Equal(1, await DisabledCountAsync(host, horizon));
        Assert.Equal(0, await DisabledCountAsync(host, atlas));
        Assert.Contains("data-app=\"video\"", column, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_catalogue_shows_the_coming_applications_and_widgets()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);

        var apps = await PageAsync(owner, "/settings/apps?add=true");
        var widgets = await PageAsync(owner, "/settings/widgets");

        Assert.Contains("LinkedIn", apps, StringComparison.Ordinal);
        Assert.Contains("Bientôt", apps, StringComparison.Ordinal);
        Assert.Contains("Installée", apps, StringComparison.Ordinal);
        Assert.Contains("Sur aucun écran", widgets, StringComparison.Ordinal);
        Assert.Contains("Bientôt", widgets, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_store_opens_a_rubric_and_a_sheet_installs_and_uninstalls_and_a_standard_application_stays_installed()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        using var off = await PostAsync(owner, "/settings/apps", "apps", ("app", "video:off"));

        var web = await PageAsync(owner, "/settings/apps?add=true&cat=GroupWeb&app=Rss");
        var video = await PageAsync(owner, "/settings/apps?add=true&app=Video");
        var split = await PageAsync(owner, "/settings/apps?add=true&app=Split");
        using var installed = await PostAsync(owner, "/settings/apps?add=true&app=Split", "install-app", ("app", "screen-split"));
        var splitInstalled = await PageAsync(owner, "/settings/apps?add=true&app=Split");
        var list = await PageAsync(owner, "/settings/apps");
        using var uninstalled = await PostAsync(owner, "/settings/apps?add=true&app=Split", "install-app", ("app", "screen-split:uninstall"));
        using var standard = await PostAsync(owner, "/settings/apps?add=true&app=Video", "install-app", ("app", "video:uninstall"));

        Assert.Contains("Flux RSS", web, StringComparison.Ordinal);
        Assert.DoesNotContain("LinkedIn", web, StringComparison.Ordinal);
        Assert.DoesNotContain("store-feature", web, StringComparison.Ordinal);
        Assert.Contains("store-sheet", web, StringComparison.Ordinal);
        Assert.DoesNotContain("Désinstaller", video, StringComparison.Ordinal);
        Assert.Contains("Installer", split, StringComparison.Ordinal);
        Assert.Equal("/settings/apps?add=true&app=Split&done=install&of=screen-split", installed.Headers.Location?.PathAndQuery);
        Assert.Contains("Désinstaller", splitInstalled, StringComparison.Ordinal);
        Assert.Contains("Découpage d’écran activée", list, StringComparison.Ordinal);
        Assert.Equal("/settings/apps?add=true&app=Split&done=uninstall&of=screen-split", uninstalled.Headers.Location?.PathAndQuery);
        Assert.Equal(0, await InPlaylistsAsync(host, horizon, db => db.InstalledApplications.CountAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(1, await DisabledCountAsync(host, horizon));
        Assert.Equal("/settings/apps?add=true&app=Video", standard.Headers.Location?.PathAndQuery);
    }

    [Fact]
    public async Task A_member_who_does_not_manage_cannot_install_from_the_store()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Paul"), MemberRole.Editor);
        var paul = await host.SignedInClientAsync(Paul);

        var sheet = await PageAsync(paul, "/settings/apps?add=true&app=Split");
        using var tried = await PostAsync(paul, "/settings/apps?add=true&app=Split", "install-app", ("app", "screen-split"));

        Assert.DoesNotContain(">Installer<", sheet, StringComparison.Ordinal);
        Assert.Equal(0, await InPlaylistsAsync(host, horizon, db => db.InstalledApplications.CountAsync(TestContext.Current.CancellationToken)));
    }

    private static Task<int> DisabledCountAsync(AccountsHost host, Guid organization) =>
        InPlaylistsAsync(host, organization, db => db.DisabledApplications.CountAsync(TestContext.Current.CancellationToken));
}
