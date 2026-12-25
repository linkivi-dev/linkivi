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

        Assert.Contains("Applications installées", before, StringComparison.Ordinal);
        Assert.DoesNotContain("Pas encore utilisée", before, StringComparison.Ordinal);
        Assert.DoesNotContain("Comptes connectés", before, StringComparison.Ordinal);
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
        Assert.Contains("<small class=\"\">1 contenu · 1 liste</small>", stillOn, StringComparison.Ordinal);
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

        Assert.Contains("<span class=\"tag tag-ok\">Activée</span>", page, StringComparison.Ordinal);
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
    public async Task The_catalogue_shows_the_coming_applications_and_the_widgets_on_and_off()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);

        var apps = await PageAsync(owner, "/settings/apps?add=true");
        var widgets = await PageAsync(owner, "/settings/widgets");

        Assert.Contains("LinkedIn", apps, StringComparison.Ordinal);
        Assert.DoesNotContain("YouTube", apps, StringComparison.Ordinal);
        Assert.DoesNotContain("Page web", apps, StringComparison.Ordinal);
        Assert.Contains("Bientôt", apps, StringComparison.Ordinal);
        Assert.Contains("Installée", apps, StringComparison.Ordinal);
        Assert.Contains("Actifs · 0", widgets, StringComparison.Ordinal);
        Assert.Contains("Inactifs · 6", widgets, StringComparison.Ordinal);
        Assert.Contains("Compte à rebours", widgets, StringComparison.Ordinal);
        Assert.Contains("QR code", widgets, StringComparison.Ordinal);
        Assert.DoesNotContain("Bientôt", widgets, StringComparison.Ordinal);
        Assert.DoesNotContain("Logo", widgets, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_announced_applications_have_a_card_and_a_page_without_anything_to_install()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);

        var documents = Shown(await PageAsync(owner, "/settings/apps?add=true&cat=GroupDocuments"));
        var team = Shown(await PageAsync(owner, "/settings/apps?add=true&cat=GroupTeam"));

        Assert.All(["PowerPoint", "Excel", "Word", "OneDrive"], name => Assert.Contains($">{name}</a>", documents, StringComparison.Ordinal));
        Assert.All(["Calendrier ICS", "Google Agenda", "Microsoft Teams", "Calendrier Outlook"], name => Assert.Contains($">{name}</a>", team, StringComparison.Ordinal));
        Assert.Contains("Équipe et agenda", team, StringComparison.Ordinal);
        Assert.DoesNotContain("store-install", team, StringComparison.Ordinal);
        foreach (var (key, fact) in new[]
        {
            ("PowerPoint", "Compte Microsoft"), ("Excel", "Compte Microsoft"), ("Word", "Compte Microsoft"), ("OneDrive", "Compte Microsoft"),
            ("Teams", "Compte Microsoft"), ("OutlookCalendar", "Compte Microsoft"), ("GoogleCalendar", "Compte Google"), ("CalendarLink", "Un lien ICS"),
        })
        {
            var page = Shown(await PageAsync(owner, $"/settings/apps?add=true&app={key}"));
            Assert.Contains("store-page is-soon", page, StringComparison.Ordinal);
            var sheet = page[page.IndexOf("store-page is-soon", StringComparison.Ordinal)..page.IndexOf("</article>", StringComparison.Ordinal)];
            Assert.Contains(fact, sheet, StringComparison.Ordinal);
            // ICS is a file format: it has no logo of its own.
            Assert.Equal(key != "CalendarLink", sheet[..sheet.IndexOf("</header>", StringComparison.Ordinal)].Contains("app-logos/", StringComparison.Ordinal));
            Assert.DoesNotContain("data-show=\"install\"", sheet, StringComparison.Ordinal);
        }

        // What the search looks in comes after, in a template.
        static string Shown(string html) => html[..html.IndexOf("<template", StringComparison.Ordinal)];
    }

    [Fact]
    public async Task The_store_opens_a_rubric_and_a_sheet_and_Installer_turns_an_application_back_on()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        using var off = await PostAsync(owner, "/settings/apps", "apps", ("app", "video:off"));

        var web = await PageAsync(owner, "/settings/apps?add=true&cat=GroupWeb&app=Rss");
        var sheet = await PageAsync(owner, "/settings/apps?add=true&app=Video");
        using var installed = await PostAsync(owner, "/settings/apps?add=true&app=Video", "install-app", ("app", "video"));

        Assert.Contains("Flux RSS", web, StringComparison.Ordinal);
        Assert.DoesNotContain("LinkedIn", web[..web.IndexOf("<template", StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.DoesNotContain("store-feature", web, StringComparison.Ordinal);
        Assert.Contains("store-page", web, StringComparison.Ordinal);
        Assert.Contains("Installer", sheet, StringComparison.Ordinal);
        Assert.Equal("/settings/apps?done=on&app=video", installed.Headers.Location?.PathAndQuery);
        Assert.Equal(0, await DisabledCountAsync(host, horizon));
    }

    [Fact]
    public async Task A_member_who_does_not_manage_cannot_install_from_the_store()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Paul"), MemberRole.Editor);
        var owner = await host.SignedInClientAsync(Owner);
        using var off = await PostAsync(owner, "/settings/apps", "apps", ("app", "video:off"));
        var paul = await host.SignedInClientAsync(Paul);

        var sheet = await PageAsync(paul, "/settings/apps?add=true&app=Video");
        using var tried = await PostAsync(paul, "/settings/apps?add=true&app=Video", "install-app", ("app", "video"));

        Assert.DoesNotContain(">Installer<", sheet, StringComparison.Ordinal);
        Assert.Equal(1, await DisabledCountAsync(host, horizon));
    }

    [Fact]
    public async Task The_store_features_another_application_to_install_at_each_opening_and_keeps_it_inside()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);

        // Canva and Google are not plugged: only Immich and Météo can be installed.
        var first = Featured(await PageAsync(owner, "/settings/apps?add=true"));
        var inside = Featured(await PageAsync(owner, $"/settings/apps?add=true&top={first}"));
        var second = Featured(await PageAsync(owner, "/settings/apps?add=true"));
        var third = Featured(await PageAsync(owner, "/settings/apps?add=true"));
        using var weather = await PostAsync(owner, "/settings/apps?add=true&app=Weather", "install-app", ("app", "weather"));
        var left = Featured(await PageAsync(owner, "/settings/apps?add=true&top=Weather"));
        var again = Featured(await PageAsync(owner, "/settings/apps?add=true"));
        using var immich = await PostAsync(owner, "/settings/apps?add=true&app=Immich", "install-app", ("app", "immich"));
        var allInstalled = await PageAsync(owner, "/settings/apps?add=true");
        var soon = Featured(allInstalled);
        var nextSoon = Featured(await PageAsync(owner, "/settings/apps?add=true"));

        Assert.Equal(["Immich", "Weather"], new[] { first, second }.Order());
        Assert.Equal(first, inside);
        Assert.Equal(first, third);
        Assert.Equal("Immich", left);
        Assert.Equal("Immich", again);

        // Nothing left to install: an announced application takes the place, without a button.
        string[] announced = ["LinkedIn", "Instagram", "PowerPoint", "Excel", "Word", "OneDrive", "CalendarLink", "GoogleCalendar", "Teams", "OutlookCalendar"];
        Assert.Contains(soon, announced);
        Assert.Contains(nextSoon, announced);
        Assert.NotEqual(soon, nextSoon);
        var feature = allInstalled[allInstalled.IndexOf("class=\"store-feature\"", StringComparison.Ordinal)..];
        feature = feature[..feature.IndexOf("</section>", StringComparison.Ordinal)];
        Assert.Contains("Bientôt", feature, StringComparison.Ordinal);
        Assert.DoesNotContain("data-show=\"install\"", feature, StringComparison.Ordinal);
    }

    private static string? Featured(string page) =>
        System.Text.RegularExpressions.Regex.Match(page, "data-featured=\"([^\"]+)\"") is { Success: true } match ? match.Groups[1].Value : null;

    private static Task<int> DisabledCountAsync(AccountsHost host, Guid organization) =>
        InPlaylistsAsync(host, organization, db => db.DisabledApplications.CountAsync(TestContext.Current.CancellationToken));
}
