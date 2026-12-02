using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Media;

/// <summary>The retouch of an image (spec medias.md, rule 14), applied by the server and seen in the playlists and on the screens.</summary>
public class MediaRetouchTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";

    [Fact]
    public async Task Saving_replaces_the_image_in_the_drafts_screens_keep_the_published_one_until_publish_and_the_original_comes_back()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, images) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "Façade");
        var facade = images[0];
        var (_, token) = await PairAsync(host, owner, "Accueil 1", zone, playlist);

        var editor = await PageAsync(owner, $"/media?retouch={facade}");
        var saved = await RetouchAsync(owner, facade, "save", ("Edit.Turns", "1"), ("Edit.Brightness", "30"));
        var retouched = await ItemAsync(host, horizon, i => i.OriginalId == facade);
        var library = await PageAsync(owner, "/media");
        var draft = MediaOf((await ItemsAsync(host, horizon, playlist)).Single());
        var pending = await PlaylistAsync(host, horizon, playlist);
        var shownBefore = (await StateAsync(Device(host, token))).Images.Single().Url;
        await PublishAsync(host, horizon, playlist);
        var shownAfter = (await StateAsync(Device(host, token))).Images.Single().Url;
        var again = await PageAsync(owner, $"/media?retouch={retouched.Id}");
        var restored = await RetouchAsync(owner, retouched.Id, "restore");
        var original = await ItemAsync(host, horizon, i => i.Id == facade);

        Assert.Contains("Retoucher « Façade »", editor, StringComparison.Ordinal);
        Assert.Contains("Utilisée dans 1 liste", editor, StringComparison.Ordinal);
        Assert.DoesNotContain("Revenir à l'original", editor, StringComparison.Ordinal);
        Assert.Equal($"/media?open={retouched.Id}&done=Retouched", saved.Headers.Location?.PathAndQuery);
        Assert.Equal(("Façade", 10, 16), (retouched.Name, retouched.Width, retouched.Height));
        Assert.Equal(1, Count(library, "class=\"media-card\""));
        Assert.Contains($"/media/{retouched.Id}/thumbnail", library, StringComparison.Ordinal);
        Assert.Equal(retouched.Id, draft);
        Assert.NotEqual(pending.PublishedRevision, pending.DraftRevision);
        Assert.Equal($"/api/player/v1/media/{facade}", shownBefore);
        Assert.Equal($"/api/player/v1/media/{retouched.Id}", shownAfter);
        Assert.Equal($"/media?open={facade}&done=Restored", restored.Headers.Location?.PathAndQuery);
        Assert.Null(original.ReplacedById);
        Assert.Equal(facade, MediaOf((await ItemsAsync(host, horizon, playlist)).Single()));
        Assert.Contains("Revenir à l'original", again, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_copy_is_a_new_media_and_a_retouch_of_an_unused_retouch_keeps_only_the_original_hidden()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        await ImportAsync(owner, ("Façade.jpg", Jpeg(40, 20)));
        var facade = (await ItemAsync(host, horizon, _ => true)).Id;

        var copied = await RetouchAsync(owner, facade, "copy", ("Edit.Ratio", "1:1"));
        var copy = await ItemAsync(host, horizon, i => i.Name == "Façade (copie)");
        await RetouchAsync(owner, facade, "save", ("Edit.X", "0"), ("Edit.Y", "0"), ("Edit.W", "0.5"), ("Edit.H", "1"));
        var first = await ItemAsync(host, horizon, i => i.OriginalId == facade && i.ReplacedById == null);
        await RetouchAsync(owner, first.Id, "save", ("Edit.FlipH", "true"));
        var items = await InMediaAsync(host, horizon, db => db.Items.AsNoTracking().ToListAsync(TestContext.Current.CancellationToken));
        var second = items.Single(i => i.OriginalId == facade && i.ReplacedById == null);
        var deleted = await PostAsync(owner, $"/media?delete={second.Id}", "delete-media");

        Assert.Equal($"/media?open={copy.Id}&done=Copied", copied.Headers.Location?.PathAndQuery);
        Assert.Equal((20, 20, null), (copy.Width, copy.Height, copy.OriginalId));
        Assert.Equal((20, 20), (first.Width, first.Height));
        Assert.Equal(3, items.Count);
        Assert.DoesNotContain(items, i => i.Id == first.Id);
        Assert.Equal(second.Id, items.Single(i => i.Id == facade).ReplacedById);
        Assert.Equal("/media?done=Deleted", deleted.Headers.Location?.PathAndQuery);
        Assert.Equal([copy.Id], await InMediaAsync(host, horizon, db => db.Items.Select(i => i.Id).ToListAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(2, Directory.GetFiles(host.MediaRoot, "*", SearchOption.AllDirectories).Length);
    }

    [Fact]
    public async Task A_viewer_downloads_but_cannot_retouch_and_a_gif_is_never_retouched()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Atlas"), MemberRole.Viewer);
        var owner = await host.SignedInClientAsync(Owner);
        await ImportAsync(owner, ("Façade.png", Png(20, 10)), ("Logo.gif", Gif()));
        var items = await InMediaAsync(host, horizon, db => db.Items.ToListAsync(TestContext.Current.CancellationToken));
        var (facade, logo) = (items.Single(i => i.Name == "Façade").Id, items.Single(i => i.Name == "Logo").Id);
        var viewer = await host.SignedInClientAsync(Paul);

        var seen = await PageAsync(viewer, $"/media?open={facade}");
        var editor = await PageAsync(viewer, $"/media?retouch={facade}");
        var refused = await RetouchAsync(viewer, facade, "save", ("Edit.Turns", "1"));
        var download = await viewer.GetAsync(new Uri($"/media/{facade}?download", UriKind.Relative), TestContext.Current.CancellationToken);
        var gif = await PageAsync(owner, $"/media?open={logo}");
        var gifEditor = await PageAsync(owner, $"/media?retouch={logo}");
        var gifPost = await RetouchAsync(owner, logo, "save", ("Edit.Turns", "1"));

        Assert.Contains("Télécharger", seen, StringComparison.Ordinal);
        Assert.DoesNotContain("Retoucher l'image", seen, StringComparison.Ordinal);
        Assert.DoesNotContain("retouch-media", editor, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal("Façade.png", download.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.DoesNotContain($"/media?retouch={logo}", gif, StringComparison.Ordinal);
        Assert.DoesNotContain("retouch-media", gifEditor, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, gifPost.StatusCode);
        Assert.Equal(2, await InMediaAsync(host, horizon, db => db.Items.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task The_viewer_follows_the_order_and_filters_of_the_page_and_a_rename_opens_the_link_asked()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var ids = await ImagesAsync(host, owner, horizon, "Coucher", "Accueil", "Bureau");
        var (coucher, accueil, bureau) = (ids[0], ids[1], ids[2]);
        var version = (await ItemAsync(host, horizon, i => i.Id == accueil)).Version.ToString(System.Globalization.CultureInfo.InvariantCulture);

        var byName = await PageAsync(owner, $"/media?open={bureau}&sort=name");
        var searched = await PageAsync(owner, $"/media?open={coucher}&q=c");
        var outside = await PageAsync(owner, $"/media?open={accueil}&q=zz");
        var path = $"/media?open={accueil}&sort=name";
        var renamed = await PostAsync(owner, path, "rename-media", ("Input.Name", "Accueil 2"), ("Input.Version", version), ("Input.Then", $"/media?open={bureau}&sort=name"));
        version = (await ItemAsync(host, horizon, i => i.Id == accueil)).Version.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var elsewhere = await PostAsync(owner, path, "rename-media", ("Input.Name", "Accueil 3"), ("Input.Version", version), ("Input.Then", "//evil.test/media"));

        Assert.Contains("2 sur 3", byName, StringComparison.Ordinal);
        Assert.Contains($"href=\"/media?open={accueil}&sort=name\"", byName, StringComparison.Ordinal);
        Assert.Contains($"href=\"/media?open={coucher}&sort=name\"", byName, StringComparison.Ordinal);
        Assert.Contains(" sur 2</span>", searched, StringComparison.Ordinal);
        Assert.DoesNotContain("viewer-count", outside, StringComparison.Ordinal);
        Assert.Equal($"/media?open={bureau}&sort=name&done=Renamed", renamed.Headers.Location?.PathAndQuery);
        Assert.Equal($"/media?open={accueil}&sort=name&done=Renamed", elsewhere.Headers.Location?.PathAndQuery);
    }

    private static Task<HttpResponseMessage> RetouchAsync(HttpClient client, Guid id, string action, params (string Key, string Value)[] fields) =>
        PostAsync(client, $"/media?retouch={id}", "retouch-media", [("Edit.Action", action), .. fields]);

    private static Task<Linkivi.Media.MediaItem> ItemAsync(AccountsHost host, Guid organization, System.Linq.Expressions.Expression<Func<Linkivi.Media.MediaItem, bool>> which) =>
        InMediaAsync(host, organization, db => db.Items.AsNoTracking().SingleAsync(which, TestContext.Current.CancellationToken));

    private static int Count(string text, string part) => (text.Length - text.Replace(part, "", StringComparison.Ordinal).Length) / part.Length;

    private static byte[] Gif()
    {
        using var bitmap = new SKBitmap(8, 8);
        bitmap.Erase(SKColors.Orange);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Gif, 100);
        return data?.ToArray() ?? [0x47, 0x49, 0x46, 0x38, 0x39, 0x61, 1, 0, 1, 0, 0x80, 0, 0, 0, 0, 0, 0xFF, 0xFF, 0xFF, 0x21, 0xF9, 4, 1, 0, 0, 0, 0, 0x2C, 0, 0, 0, 0, 1, 0, 1, 0, 0, 2, 2, 0x44, 1, 0, 0x3B];
    }
}
