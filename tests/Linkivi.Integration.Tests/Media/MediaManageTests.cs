using System.Globalization;
using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Media.Contracts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Media;

public class MediaManageTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";

    [Fact]
    public async Task An_editor_renames_a_media_a_stale_form_is_refused_then_deletes_it_with_its_files()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Atlas"), MemberRole.Editor);
        var editor = await host.SignedInClientAsync(Paul);
        await ImportAsync(editor, ("IMG_2041.jpg", Jpeg(20, 10)));
        var item = await InMediaAsync(host, horizon, db => db.Items.SingleAsync(TestContext.Current.CancellationToken));
        var version = item.Version.ToString(CultureInfo.InvariantCulture);
        var path = $"/media?open={item.Id}";

        var dialog = await PageAsync(editor, path);
        var renamed = await PostAsync(editor, path, "rename-media", ("Input.Name", "  Façade  "), ("Input.Version", version));
        var stale = await TextAsync(await PostAsync(editor, path, "rename-media", ("Input.Name", "Hall"), ("Input.Version", version)));
        var empty = await TextAsync(await PostAsync(editor, path, "rename-media", ("Input.Name", " "), ("Input.Version", version)));
        var confirm = await PageAsync(editor, $"/media?delete={item.Id}");
        var deleted = await PostAsync(editor, $"/media?delete={item.Id}", "delete-media");

        Assert.Contains("Utilisée par", dialog, StringComparison.Ordinal);
        Assert.Contains("Aucune liste", dialog, StringComparison.Ordinal);
        Assert.Contains("par Claire Martin", dialog, StringComparison.Ordinal);
        Assert.Equal($"/media?open={item.Id}&done=Renamed", renamed.Headers.Location?.PathAndQuery);
        Assert.Contains("Ce média a changé, rechargez la page.", stale, StringComparison.Ordinal);
        Assert.Contains("Donnez un nom au média.", empty, StringComparison.Ordinal);
        Assert.Contains("Supprimer « Façade » ?", confirm, StringComparison.Ordinal);
        Assert.Equal("/media?done=Deleted", deleted.Headers.Location?.PathAndQuery);
        Assert.Equal(0, await InMediaAsync(host, horizon, db => db.Items.CountAsync(TestContext.Current.CancellationToken)));
        Assert.Empty(Directory.GetFiles(host.MediaRoot, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task A_media_used_by_a_playlist_names_it_and_cannot_be_deleted()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync()) { Services = s => s.AddScoped<IMediaUsage, Bienvenue>() };
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        await ImportAsync(owner, ("Façade.jpg", Jpeg(20, 10)));
        var id = await InMediaAsync(host, horizon, db => db.Items.Select(i => i.Id).SingleAsync(TestContext.Current.CancellationToken));
        var token = await AccountsHost.FormTokenAsync(owner, "/media");

        var dialog = await PageAsync(owner, $"/media?delete={id}");
        var posted = await owner.PostAsync(new Uri($"/media?delete={id}", UriKind.Relative), new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["_handler"] = "delete-media",
            ["__RequestVerificationToken"] = token,
        }), TestContext.Current.CancellationToken);

        Assert.Contains("« Façade » est utilisée", dialog, StringComparison.Ordinal);
        Assert.Contains("Retirez-la d'abord de ces listes : Bienvenue, Hall d'entrée.", dialog, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, posted.StatusCode);
        Assert.Equal(1, await InMediaAsync(host, horizon, db => db.Items.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task A_viewer_sees_the_library_but_cannot_import_rename_or_delete()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Atlas"), MemberRole.Viewer);
        await ImportAsync(await host.SignedInClientAsync(Owner), ("Façade.jpg", Jpeg(20, 10)));
        var id = await InMediaAsync(host, horizon, db => db.Items.Select(i => i.Id).SingleAsync(TestContext.Current.CancellationToken));
        var viewer = await host.SignedInClientAsync(Paul);

        var library = await PageAsync(viewer, "/media");
        var dialog = await PageAsync(viewer, $"/media?open={id}");
        var import = await ImportAsync(viewer, ("Hall.png", Png(4, 4)));
        var rename = await PostAsync(viewer, $"/media?open={id}", "rename-media", ("Input.Name", "Hall"), ("Input.Version", "0"));
        var file = await viewer.GetAsync(new Uri($"/media/{id}", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Contains("Façade", library, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/media?import=true\"", library, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Input.Name\"", dialog, StringComparison.Ordinal);
        Assert.DoesNotContain($"/media?delete={id}", dialog, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, import.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, rename.StatusCode);
        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Equal(["Façade"], await InMediaAsync(host, horizon, db => db.Items.Select(i => i.Name).ToListAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task The_files_are_checked_again_at_each_display_and_a_removed_member_reads_nothing()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var membership = await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Atlas"), MemberRole.Editor);
        var editor = await host.SignedInClientAsync(Paul);
        await ImportAsync(editor, ("Façade.jpg", Jpeg(20, 10)));
        var id = await InMediaAsync(host, horizon, db => db.Items.Select(i => i.Id).SingleAsync(TestContext.Current.CancellationToken));
        var address = new Uri($"/media/{id}", UriKind.Relative);

        var first = await editor.GetAsync(address, TestContext.Current.CancellationToken);
        using var again = new HttpRequestMessage(HttpMethod.Get, address);
        again.Headers.IfNoneMatch.Add(first.Headers.ETag!);
        var unchanged = await editor.SendAsync(again, TestContext.Current.CancellationToken);
        await InAsync(host, horizon, db => db.Memberships.Where(m => m.Id == membership).ExecuteDeleteAsync(TestContext.Current.CancellationToken));
        using var removed = new HttpRequestMessage(HttpMethod.Get, address);
        removed.Headers.IfNoneMatch.Add(first.Headers.ETag!);
        var refused = await editor.SendAsync(removed, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.True(first.Headers.CacheControl is { Private: true, NoCache: false } cache && cache.MaxAge == TimeSpan.FromDays(30), $"Cache-Control: {first.Headers.CacheControl}");
        Assert.NotNull(first.Headers.ETag);
        Assert.False(first.Headers.Contains("Set-Cookie"), "A picture does not renew the session cookie, which would forbid caching it.");
        Assert.Equal("image/jpeg", first.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.NotModified, unchanged.StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, refused.StatusCode);
        Assert.NotEqual(HttpStatusCode.NotModified, refused.StatusCode);
    }

    [Fact]
    public async Task Search_finds_by_name_and_more_shows_the_next_sixty()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var image = Png(4, 4);
        for (var batch = 0; batch < 4; batch++)
        {
            await ImportAsync(owner, Enumerable.Range(1, 20).Select(i => ($"Photo {(batch * 20) + i}.png", image)).ToArray());
        }

        await ImportAsync(owner, ("Façade 100%.png", image));

        var first = await PageAsync(owner, "/media");
        var all = await PageAsync(owner, "/media?count=120");
        var found = await PageAsync(owner, "/media?q=fa%C3%87ADE%20100%25");
        var none = await PageAsync(owner, "/media?q=Hall");

        Assert.Equal(60, Count(first, "class=\"media-card\""));
        Assert.Contains("Afficher plus", first, StringComparison.Ordinal);
        Assert.Equal(81, Count(all, "class=\"media-card\""));
        Assert.DoesNotContain("Afficher plus", all, StringComparison.Ordinal);
        Assert.Equal(1, Count(found, "class=\"media-card\""));
        Assert.Contains("Aucun média ne correspond à « Hall ».", none, StringComparison.Ordinal);
        Assert.Equal(81, await InMediaAsync(host, horizon, db => db.Items.CountAsync(TestContext.Current.CancellationToken)));
    }

    private static int Count(string text, string part) => (text.Length - text.Replace(part, "", StringComparison.Ordinal).Length) / part.Length;

    /// <summary>A playlist module that uses every media, until the real one exists.</summary>
    private sealed class Bienvenue : IMediaUsage
    {
        public Task<IReadOnlyList<string>> UsedByAsync(Guid mediaId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>(["Hall d'entrée", "Bienvenue"]);

        public Task<IReadOnlyList<Guid>> UsedAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<IReadOnlyList<MediaUser>> UsersAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<MediaUser>>([]);

        public Task ReplaceAsync(Guid replaced, Guid replacement, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
