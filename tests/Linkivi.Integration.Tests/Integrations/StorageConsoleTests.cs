using System.Net;
using System.Net.Http.Json;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Integrations;
using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Integrations.IntegrationSteps;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Integrations;

/// <summary>The object store of the media in Console › Intégrations (administration.md, rules 24 to 27), with the fake store.</summary>
public class StorageConsoleTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    private const string Secret = "s3-secret-horizon-2026";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Test_says_what_is_wrong_and_saving_sends_new_media_to_the_store_where_the_browser_reads_them()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);
        await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);

        var missing = await TextAsync(await StorageAsync(team, "test", Keys(bucket: "")));
        var http = await TextAsync(await StorageAsync(team, "test", [("Address", "http://s3.example.test"), ("Region", "eu-1"), .. Keys(provider: "other")]));
        var refused = await TextAsync(await StorageAsync(team, "test", Keys(access: "refuse-ek7q")));
        var unknown = await TextAsync(await StorageAsync(team, "test", Keys(bucket: "missing-medias")));
        var open = await TextAsync(await StorageAsync(team, "test", Keys(bucket: "public-medias")));
        var tested = await TextAsync(await StorageAsync(team, "test", Keys()));
        using var saved = await StorageAsync(team, "save", Keys());
        var list = await PageAsync(team, Where(saved));
        var (row, events) = await RowAsync(host, "storage");
        var media = await ImportedAsync(host, owner, "Façade.png");
        using var read = await owner.GetAsync(new Uri($"/media/{media}", UriKind.Relative), Token);
        var image = await owner.GetByteArrayAsync(read.Headers.Location, Token);

        Assert.Contains("data-storage-result=\"Missing\"", missing, StringComparison.Ordinal);
        Assert.Contains("data-storage-result=\"AddressInvalid\"", http, StringComparison.Ordinal);
        Assert.Contains("data-storage-result=\"Refused\"", refused, StringComparison.Ordinal);
        Assert.Contains("InvalidAccessKeyId", refused, StringComparison.Ordinal);
        Assert.Contains("data-storage-result=\"BucketMissing\"", unknown, StringComparison.Ordinal);
        Assert.Contains("data-storage-result=\"BucketPublic\"", open, StringComparison.Ordinal);
        Assert.Contains("data-storage-result=\"Accepted\"", tested, StringComparison.Ordinal);
        Assert.Contains("data-storage-versions=\"off\"", tested, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, tested, StringComparison.Ordinal);
        Assert.Equal($"{Page}?done=plugged&key=storage", Where(saved));
        Assert.Contains("The object storage is plugged in.", list, StringComparison.Ordinal);
        Assert.Equal(("https://s3.pub1.infomaniak.cloud/", "us-east-1", "linkivi-medias", "EK7Q0B3XWZ9LP2M9"), (row!.Address, row.Region, row.Bucket, row.ClientId));
        Assert.DoesNotContain(Secret, row.Secret, StringComparison.Ordinal);
        Assert.Equal([ProviderAction.Plugged, ProviderAction.BrowsersAllowed], events.Select(e => e.Action));
        Assert.Equal(HttpStatusCode.Redirect, read.StatusCode);
        Assert.StartsWith("/media/store/", read.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Equal((true, TimeSpan.FromSeconds(3000)), (read.Headers.CacheControl!.Private, read.Headers.CacheControl.MaxAge));
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], image[..4]);
        Assert.Empty(DiskMedia(host));
    }

    [Fact]
    public async Task Media_left_on_the_disk_move_to_the_store_and_unplugging_waits_while_the_store_holds_media()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);
        await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var media = await ImportedAsync(host, owner, "Hall.png");
        using var fromDisk = await owner.GetAsync(new Uri($"/media/{media}", UriKind.Relative), Token);
        using var _ = await StorageAsync(team, "save", Keys());

        var before = await PageAsync(team, $"{Page}?plug=storage");
        using var move = await StorageAsync(team, "move");
        var moved = await MovedAsync(host);
        var after = await PageAsync(team, $"{Page}?plug=storage");
        using var unplug = await StorageAsync(team, "unplug");
        using var read = await owner.GetAsync(new Uri($"/media/{media}", UriKind.Relative), Token);
        var (row, events) = await RowAsync(host, "storage");

        Assert.Equal(HttpStatusCode.OK, fromDisk.StatusCode);
        Assert.Contains("data-move-left", before, StringComparison.Ordinal);
        Assert.Contains("2 files", before, StringComparison.Ordinal);
        Assert.True(moved, "The files stayed on the disk.");
        Assert.Contains("data-move-done", after, StringComparison.Ordinal);
        Assert.Contains("Not possible while the object storage holds media.", after, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, unplug.StatusCode);
        Assert.NotNull(row);
        Assert.Contains(ProviderAction.MoveStarted, events.Select(e => e.Action));
        Assert.StartsWith("/media/store/", read.Headers.Location?.OriginalString, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Keys_on_the_server_win_and_only_the_team_reaches_the_window()
    {
        await using var host = TeamHost(
            await postgres.CreateDatabaseAsync(),
            ("Storage:S3:Address", "https://s3.pub1.infomaniak.cloud"), ("Storage:S3:Bucket", "linkivi-serveur"), ("Storage:S3:AccessKey", "EKSERVER0001"),
            ("Storage:S3:SecretKey", Secret));
        var team = await host.SignedInClientAsync(Team);
        await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);

        var window = await PageAsync(team, $"{Page}?plug=storage");
        using var refused = await StorageAsync(team, "save", Keys());
        var forOwner = await owner.GetAsync(new Uri($"{Page}?plug=storage", UriKind.Relative), Token);
        await using var scope = host.Request();
        var keys = await scope.ServiceProvider.GetRequiredService<Linkivi.Integrations.Contracts.IMediaStoreKeys>().GetAsync(Token);

        Assert.Contains("Storage__S3__Address", window, StringComparison.Ordinal);
        Assert.Contains("linkivi-serveur", window, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, window, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        Assert.Null((await RowAsync(host, "storage")).Row);
        Assert.NotEqual(HttpStatusCode.OK, forOwner.StatusCode);
        Assert.Equal(new ObjectStoreKeys("https://s3.pub1.infomaniak.cloud", "us-east-1", "linkivi-serveur", "EKSERVER0001", Secret), keys);
    }

    [Fact]
    public async Task A_screen_downloads_its_media_from_the_store_through_a_signed_link_and_an_older_player_through_the_server()
    {
        await using var host = TeamHost(
            await postgres.CreateDatabaseAsync(),
            ("Storage:S3:Address", "https://s3.pub1.infomaniak.cloud"), ("Storage:S3:Bucket", "linkivi-serveur"), ("Storage:S3:AccessKey", "EKSERVER0001"),
            ("Storage:S3:SecretKey", Secret));
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await Screens.ScreenPairingTests.ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, images) = await Screens.ScreenSteps.PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "Façade");
        var other = await Playlists.PlaylistSteps.ImagesAsync(host, owner, horizon, "Équipe");
        var (_, token) = await Screens.ScreenSteps.PairAsync(host, owner, "Accueil 1", zone, playlist);
        var device = Screens.ScreenSteps.Device(host, token);

        var link = await device.GetFromJsonAsync<Linkivi.Screens.Player.PlayerMediaLink>($"/api/player/v1/media/{images[0]}/link", Token);
        using var stored = await host.CreateClient().GetAsync(new Uri(link!.Url!, UriKind.Relative), Token);
        using var older = await device.GetAsync(new Uri($"/api/player/v1/media/{images[0]}", UriKind.Relative), Token);
        using var notShown = await device.GetAsync(new Uri($"/api/player/v1/media/{other[0]}/link", UriKind.Relative), Token);
        using var anonymous = await host.CreateClient().GetAsync(new Uri($"/api/player/v1/media/{images[0]}/link", UriKind.Relative), Token);

        Assert.StartsWith("/media/store/", link.Url, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, stored.StatusCode);
        Assert.Equal("image/png", stored.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.OK, older.StatusCode);
        Assert.Equal(await stored.Content.ReadAsByteArrayAsync(Token), await older.Content.ReadAsByteArrayAsync(Token));
        Assert.Equal(HttpStatusCode.NotFound, notShown.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Empty(DiskMedia(host));
    }

    internal static (string Key, string Value)[] Keys(string bucket = "linkivi-medias", string access = "EK7Q0B3XWZ9LP2M9", string provider = "infomaniak") =>
        [("Provider", provider), ("Bucket", bucket), ("AccessKey", access), ("SecretKey", Secret)];

    /// <summary>A button of the window of the object store, with its fields.</summary>
    internal static async Task<HttpResponseMessage> StorageAsync(HttpClient team, string action, params (string Key, string Value)[] fields)
    {
        var path = $"{Page}?plug=storage";
        var token = await AccountsHost.FormTokenAsync(team, path);
        using var form = new MultipartFormDataContent
        {
            { new StringContent("storage"), "_handler" },
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent(action), "Do" },
        };
        foreach (var (name, value) in fields)
        {
            form.Add(new StringContent(value), name);
        }

        return await team.PostAsync(new Uri(path, UriKind.Relative), form, Token);
    }

    private static async Task<Guid> ImportedAsync(AccountsHost host, HttpClient owner, string name)
    {
        using var _ = await ImportAsync(owner, (name, Png(30, 50)));
        await using var scope = host.Request();
        var db = scope.ServiceProvider.GetRequiredService<Linkivi.Media.MediaDbContext>();
        return await db.Items.IgnoreQueryFilters().Select(i => i.Id).SingleAsync(Token);
    }

    /// <summary>The files of the media on the server's disk, without the fake store.</summary>
    private static string[] DiskMedia(AccountsHost host) => !Directory.Exists(host.MediaRoot)
        ? []
        : [.. Directory.EnumerateDirectories(host.MediaRoot).Where(d => !Path.GetFileName(d).StartsWith('.'))
            .SelectMany(d => Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories))];

    private static async Task<bool> MovedAsync(AccountsHost host)
    {
        for (var i = 0; i < 100 && DiskMedia(host).Length > 0; i++)
        {
            await Task.Delay(100, Token);
        }

        return DiskMedia(host).Length == 0;
    }
}
