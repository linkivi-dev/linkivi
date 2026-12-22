using System.Net;
using Linkivi.Immich;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Integration.Tests.Media;
using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Immich.ImmichAccountTests;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Immich;

/// <summary>
/// The tab « Immich » of the page Médias (medias.md, rule 24; ADR 0039), with the fake Immich: albums, an album open with « Afficher plus » and
/// its kinds, thumbnails read through Linkivi for the members only, « Copier dans la médiathèque », and a key refused.
/// </summary>
public class ImmichMediaTabTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Viewer = "lucas@horizon-sa.test";
    private const string Other = "lea@atlas.test";
    private const string Server = "https://photos.horizon-sa.ch";

    /// <summary>« Vie de l'entreprise » (24 items, videos at 3, 13 and 23) and « Événements 2026 » (70 items, 4 videos) of the fake Immich.</summary>
    private const string Life = "00000001-0000-4000-8000-0000ffffffff";
    private const string Events = "00000003-0000-4000-8000-0000ffffffff";
    private const string FirstPhoto = "00000001-0000-4000-8000-000000000000";
    private const string FirstVideo = "00000001-0000-4000-8000-000000000003";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_tab_lists_the_albums_and_an_album_opens_by_sixty_and_by_kind()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var before = await PageAsync(owner, "/media");
        using var _ = await InstallAsync(owner);
        var empty = await PageAsync(owner, "/media/immich");
        using var __ = await SubmitAsync(owner, Server, "secret-key-Qx7d", "connect");

        var library = await PageAsync(owner, "/media");
        var albums = await PageAsync(owner, "/media/immich");
        var search = await PageAsync(owner, "/media/immich?q=SIÈGE");
        var events = await PageAsync(owner, $"/media/immich?album={Events}");
        var more = await PageAsync(owner, $"/media/immich?album={Events}&count=120");
        var videos = await PageAsync(owner, $"/media/immich?album={Events}&kind=videos");
        var media = await InMediaAsync(host, horizon, db => db.Items.IgnoreQueryFilters().CountAsync(Ct));

        Assert.DoesNotContain("href=\"/media/immich\"", before, StringComparison.Ordinal);
        Assert.Contains("href=\"/media/immich\"", library, StringComparison.Ordinal);
        Assert.Contains("data-immich-state=\"none\"", empty, StringComparison.Ordinal);
        Assert.Contains("6 albums", albums, StringComparison.Ordinal);
        Assert.True(albums.IndexOf("Siège", StringComparison.Ordinal) < albums.IndexOf("Archives", StringComparison.Ordinal));
        Assert.Contains("24 éléments", albums, StringComparison.Ordinal);
        Assert.Contains("1 album", search, StringComparison.Ordinal);
        Assert.Equal(60, Count(events, "data-immich-item="));
        Assert.Contains("Afficher plus", events, StringComparison.Ordinal);
        Assert.Contains("Événements 2026", events, StringComparison.Ordinal);
        Assert.Equal(70, Count(more, "data-immich-item="));
        Assert.DoesNotContain("Afficher plus", more, StringComparison.Ordinal);
        Assert.Equal(4, Count(videos, "data-immich-item="));
        Assert.Equal(0, media);
    }

    [Fact]
    public async Task Thumbnails_and_videos_go_through_Linkivi_to_the_members_of_the_company_only()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await host.VerifiedAccountAsync(Other, "Atlas");
        var owner = await host.SignedInClientAsync(Owner);
        var lea = await host.SignedInClientAsync(Other);
        using var _ = await InstallAsync(owner);
        using var __ = await SubmitAsync(owner, Server, "secret-key-Qx7d", "connect");
        using var ___ = await InstallAsync(lea);

        using var thumbnail = await owner.GetAsync(new Uri($"/immich/items/{FirstPhoto}", UriKind.Relative), Ct);
        using var preview = await owner.GetAsync(new Uri($"/immich/items/{FirstPhoto}?size=preview", UriKind.Relative), Ct);
        using var video = await owner.GetAsync(new Uri($"/immich/items/{FirstVideo}?size=video", UriKind.Relative), Ct);
        using var atlas = await lea.GetAsync(new Uri($"/immich/items/{FirstPhoto}", UriKind.Relative), Ct);
        using var nobody = await host.CreateClient().GetAsync(new Uri($"/immich/items/{FirstPhoto}", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, thumbnail.StatusCode);
        Assert.Equal("image/jpeg", thumbnail.Content.Headers.ContentType?.MediaType);
        Assert.True(thumbnail.Headers.CacheControl is { Private: true, MaxAge.TotalSeconds: 3600 });
        Assert.True((await preview.Content.ReadAsByteArrayAsync(Ct)).Length > (await thumbnail.Content.ReadAsByteArrayAsync(Ct)).Length);
        Assert.Equal("video/mp4", video.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, atlas.StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, nobody.StatusCode);
    }

    [Fact]
    public async Task A_photo_is_copied_into_the_library_by_an_editor_and_a_viewer_only_looks()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Viewer, "Lucas"), MemberRole.Viewer);
        var owner = await host.SignedInClientAsync(Owner);
        var viewer = await host.SignedInClientAsync(Viewer);
        using var _ = await InstallAsync(owner);
        using var __ = await SubmitAsync(owner, Server, "secret-key-Qx7d", "connect");
        var path = $"/media/immich?album={Life}&open={FirstPhoto}";

        var looked = await PageAsync(viewer, path);
        var opened = await PageAsync(owner, path);
        using var copied = await PostAsync(owner, path, "copy-immich");
        await LibraryCopySteps.EndedAsync(owner);
        var done = await PageAsync(owner, Where(copied));
        var names = await InMediaAsync(host, horizon, db => db.Items.Select(m => m.Name).ToListAsync(Ct));

        Assert.Contains("IMG_1000.jpg", looked, StringComparison.Ordinal);
        Assert.DoesNotContain("copy-immich", looked, StringComparison.Ordinal);
        Assert.Contains("1 sur 24", opened, StringComparison.Ordinal);
        Assert.Contains("Photo · 4032 × 3024 · paysage", opened, StringComparison.Ordinal);
        Assert.Contains($"{Server}/photos/{FirstPhoto}", opened, StringComparison.Ordinal);
        Assert.Contains("copy-immich", opened, StringComparison.Ordinal);
        Assert.Equal(path, Where(copied));
        Assert.Contains("Dans la médiathèque", done, StringComparison.Ordinal);
        Assert.Single(names);
        Assert.StartsWith("IMG_1000", names[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_key_refused_by_Immich_puts_the_server_to_reconnect()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);
        using var __ = await SubmitAsync(owner, Server, "secret-key-Qx7d", "connect");
        await InImmichAsync(host, horizon, async (db, scope) =>
        {
            var account = await db.Accounts.SingleAsync(Ct);
            account.ApiKey = scope.GetRequiredService<IDataProtectionProvider>().CreateProtector(ImmichAccountService.KeyPurpose).Protect("refuse-now");
            await db.SaveChangesAsync(Ct);
        });

        var tab = await PageAsync(owner, "/media/immich");
        var lost = await InImmichAsync(host, horizon, (db, _) => db.Accounts.Select(a => a.LostAt).SingleAsync(Ct));
        var settings = await PageAsync(owner, "/settings/apps");

        Assert.Contains("data-immich-state=\"lost\"", tab, StringComparison.Ordinal);
        Assert.Contains("Changer la clé", tab, StringComparison.Ordinal);
        Assert.NotNull(lost);
        Assert.Contains("data-immich-lost", settings, StringComparison.Ordinal);
    }

    private static int Count(string page, string marker) => page.Split(marker).Length - 1;

    private static string Where(HttpResponseMessage response) =>
        response.Headers.Location is { IsAbsoluteUri: true } absolute ? absolute.PathAndQuery : response.Headers.Location?.OriginalString ?? "";

    private static async Task InImmichAsync(AccountsHost host, Guid organization, Func<ImmichDbContext, IServiceProvider, Task> work) =>
        await InImmichAsync(host, organization, async (db, scope) =>
        {
            await work(db, scope);
            return true;
        });

    private static async Task<T> InImmichAsync<T>(AccountsHost host, Guid organization, Func<ImmichDbContext, IServiceProvider, Task<T>> work)
    {
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        return await work(scope.ServiceProvider.GetRequiredService<ImmichDbContext>(), scope.ServiceProvider);
    }
}
