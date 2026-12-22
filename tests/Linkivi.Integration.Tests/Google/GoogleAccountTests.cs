using System.Net;
using Linkivi.Google;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Google.GoogleSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Google;

/// <summary>
/// Google Slides installed from the Store and the company's Google account (applications.md, rules 120 and 121; connexions.md, « Compte Google »;
/// ADR 0043), with the fake Google.
/// </summary>
public class GoogleAccountTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Editor = "paul@horizon-sa.test";
    private const string Other = "lea@atlas.test";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Installed_Google_Slides_asks_for_the_account_and_connecting_it_keeps_the_token_protected()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);

        using var installed = await InstallAsync(owner);
        var ask = await PageAsync(owner, Where(installed));
        using var back = await ConnectAsync(owner);
        var settings = await PageAsync(owner, Where(back));
        var account = await AccountAsync(host, horizon);

        Assert.Equal("/settings/apps?done=install&app=google-slides&connect=google-slides", Where(installed));
        Assert.Contains("Connecter votre compte Google", ask, StringComparison.Ordinal);
        Assert.Contains("Voir vos autres fichiers", ask, StringComparison.Ordinal);
        Assert.Equal("/settings/apps?google=connected", Where(back));
        Assert.Contains("Le compte Google affichage@horizon-sa.example est connecté.", settings, StringComparison.Ordinal);
        Assert.Contains("Compte Google · aucun fichier choisi · connecté le", settings, StringComparison.Ordinal);
        Assert.Contains("data-google-auto=\"on\"", settings, StringComparison.Ordinal);
        Assert.DoesNotContain("fake-refresh", account!.RefreshToken, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("refuse", "refused", "Accès refusé dans Google. Rien n’a été enregistré.")]
    [InlineData("untick", "unticked", "La case d’accès aux fichiers n’a pas été cochée dans Google.")]
    public async Task Refused_or_with_the_box_left_empty_no_account_is_kept(string answer, string outcome, string message)
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);

        using var back = await ConnectAsync(owner, answer);
        var page = await PageAsync(owner, Where(back));

        Assert.Equal($"/settings/apps?google={outcome}", Where(back));
        Assert.Contains(message, page, StringComparison.Ordinal);
        Assert.Contains("Recommencer", page, StringComparison.Ordinal);
        Assert.Null(await AccountAsync(host, horizon));
    }

    [Fact]
    public async Task Blocked_by_the_Google_organization_the_window_says_who_can_allow_Linkivi()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);
        var link = await StartAsync(owner);

        using var back = await owner.GetAsync(new Uri(link[..link.IndexOf("&code=", StringComparison.Ordinal)] + "&error=admin_policy_enforced", UriKind.Relative), Ct);

        Assert.Equal("/settings/apps?google=blocked", Where(back));
        Assert.Contains("Son administrateur doit autoriser Linkivi.", await PageAsync(owner, Where(back)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_answer_is_used_once_and_a_forged_state_is_refused()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);

        using var forged = await owner.GetAsync(new Uri((await StartAsync(owner)).Replace("state=", "state=x", StringComparison.Ordinal), UriKind.Relative), Ct);
        var link = await StartAsync(owner);
        using var connected = await owner.GetAsync(new Uri(link, UriKind.Relative), Ct);
        using var replayed = await owner.GetAsync(new Uri(link, UriKind.Relative), Ct);

        Assert.Equal("/settings/apps?google=failed", Where(forged));
        Assert.Equal("/settings/apps?google=connected", Where(connected));
        Assert.Equal("/settings/apps?google=failed", Where(replayed));
    }

    [Fact]
    public async Task An_editor_sees_the_account_but_neither_connects_nor_disconnects_it()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Editor, "Paul SA"), MemberRole.Editor);
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);
        using var __ = await ConnectAsync(owner);
        var editor = await host.SignedInClientAsync(Editor);

        using var connect = await editor.GetAsync(new Uri("/google/connect", UriKind.Relative), Ct);
        var page = await PageAsync(editor, "/settings/apps?disconnect=google-slides");
        using var post = await PostAsync(editor, "/settings/apps", "google-disconnect");

        Assert.Equal("/settings/apps", Where(connect));
        Assert.Contains("Compte Google · géré par les administrateurs", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Déconnecter", page, StringComparison.Ordinal);
        Assert.NotEqual(HttpStatusCode.Redirect, post.StatusCode);
        Assert.NotNull(await AccountAsync(host, horizon));
    }

    [Fact]
    public async Task Disconnecting_or_uninstalling_revokes_the_access()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);
        using var __ = await ConnectAsync(owner);

        using var disconnected = await PostAsync(owner, "/settings/apps?disconnect=google-slides", "google-disconnect");
        var after = await PageAsync(owner, Where(disconnected));
        using var ___ = await ConnectAsync(owner);
        using var uninstalled = await PostAsync(owner, "/settings/apps?uninstall=google-slides", "uninstall-app", ("app", "google-slides"));

        Assert.Equal("/settings/apps?google=disconnected", Where(disconnected));
        Assert.Contains("Aucun compte Google connecté", after, StringComparison.Ordinal);
        Assert.Equal("/settings/apps?done=uninstall&app=google-slides", Where(uninstalled));
        Assert.Null(await AccountAsync(host, horizon));
        Assert.Equal(2, host.Service<FakeGoogleProvider>().Revoked.Count);
        Assert.All(host.Service<FakeGoogleProvider>().Revoked, t => Assert.StartsWith("fake-refresh-", t, StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_same_Google_account_connected_again_or_used_by_another_company_is_not_revoked()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        await host.VerifiedAccountAsync(Other, "Atlas");
        var (owner, lea) = (await host.SignedInClientAsync(Owner), await host.SignedInClientAsync(Other));
        foreach (var client in new[] { owner, lea })
        {
            using var _ = await InstallAsync(client);
            using var __ = await ConnectAsync(client);
        }

        using var again = await ConnectAsync(owner);
        using var left = await PostAsync(owner, "/settings/apps?disconnect=google-slides", "google-disconnect");
        var shared = host.Service<FakeGoogleProvider>().Revoked.Count;
        host.Service<FakeGoogleProvider>().Email = "ecrans@atlas.example";
        using var another = await ConnectAsync(lea);

        Assert.Equal("/settings/apps?google=connected", Where(again));
        Assert.Equal((0, 1), (shared, host.Service<FakeGoogleProvider>().Revoked.Count));
    }

    [Fact]
    public async Task Another_company_sees_neither_the_account_nor_the_files_nor_the_copies()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Other, "Atlas"));
        var owner = await host.SignedInClientAsync(Owner);
        var list = await CreateAsync(owner, "Accueil");
        await ReadyAsync(owner, list, "fake-home");
        using var added = await AddAsync(owner, list, await VersionAsync(host, horizon, list), "fake-home");
        var copy = Assert.Single(await FinishedAsync(host, horizon));
        var lea = await host.SignedInClientAsync(Other);
        using var _ = await InstallAsync(lea);
        var theirs = await CreateAsync(lea, "Bienvenue");

        var settings = await PageAsync(lea, "/settings/apps");
        using var __ = await ConnectAsync(lea);
        var window = await PageAsync(lea, $"/playlists/{theirs}?add=google-slides");
        using var progress = await lea.GetAsync(new Uri($"/google/copies/{copy.Id}", UriKind.Relative), Ct);
        using var thumbnail = await lea.GetAsync(new Uri("/google/files/fake-home/thumbnail", UriKind.Relative), Ct);
        using var mine = await owner.GetAsync(new Uri("/google/files/fake-home/thumbnail", UriKind.Relative), Ct);

        Assert.Contains("Aucun compte Google connecté", settings, StringComparison.Ordinal);
        Assert.Contains("Aucune présentation choisie", window, StringComparison.Ordinal);
        Assert.DoesNotContain("Écran d’accueil", window, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, progress.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, thumbnail.StatusCode);
        Assert.Equal(HttpStatusCode.OK, mine.StatusCode);
        Assert.Equal(0, await InGoogleAsync(host, atlas, db => db.Files.CountAsync(Ct)));
        Assert.Equal(0, await InGoogleAsync(host, atlas, db => db.Copies.CountAsync(Ct)));
    }

    [Fact]
    public async Task Only_who_edits_gets_what_the_window_of_Google_needs()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Editor, "Paul SA"), MemberRole.Viewer);
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);
        using var before = await owner.GetAsync(new Uri("/google/picker", UriKind.Relative), Ct);
        using var __ = await ConnectAsync(owner);
        var viewer = await host.SignedInClientAsync(Editor);

        using var given = await owner.GetAsync(new Uri("/google/picker", UriKind.Relative), Ct);
        using var refused = await viewer.GetAsync(new Uri("/google/picker", UriKind.Relative), Ct);
        var body = await given.Content.ReadAsStringAsync(Ct);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, before.StatusCode);
        Assert.Contains("\"project\":\"4242\"", body, StringComparison.Ordinal);
        Assert.Contains("fake-access-", body, StringComparison.Ordinal);
        Assert.DoesNotContain("fake-refresh", body, StringComparison.Ordinal);
        Assert.True(given.Headers.CacheControl!.NoStore);
        Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
    }

    private static Task<GoogleAccount?> AccountAsync(Accounts.AccountsHost host, Guid organization) =>
        InGoogleAsync(host, organization, db => db.Accounts.AsNoTracking().SingleOrDefaultAsync(Ct));
}
