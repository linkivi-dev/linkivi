using System.Text.Json;
using Linkivi.Immich;
using Linkivi.Immich.Contracts;

namespace Linkivi.Integration.Tests.Immich;

/// <summary>The answers of Immich 3 and 4 read by Linkivi (ADR 0039): only the fields both versions share.</summary>
public class ImmichJsonTests
{
    [Theory]
    [InlineData("Full", 302, true)]
    [InlineData("Full", 307, true)]
    [InlineData("Full", 200, false)]
    [InlineData("Full", 404, false)]
    [InlineData("Preview", 302, false)]
    [InlineData("Video", 302, false)]
    public void Only_a_large_picture_sent_as_its_original_asks_for_the_original(string wanted, int status, bool original) =>
        Assert.Equal(original, WebImmichServer.ToOriginal(Enum.Parse<ImmichWanted>(wanted), (System.Net.HttpStatusCode)status));

    [Fact]
    public void An_album_and_the_items_of_a_search_are_read_and_other_kinds_are_left_out()
    {
        using var album = JsonDocument.Parse("""
            {"id":"a1","albumName":"Siège","assetCount":134,"updatedAt":"2026-12-19T18:42:00.000Z","albumThumbnailAssetId":"p1","shared":true}
            """);
        using var search = JsonDocument.Parse("""
            {"assets":{"count":3,"total":3,"nextPage":null,"items":[
              {"id":"p1","type":"IMAGE","originalFileName":"IMG_4118.HEIC","width":null,"height":null,"localDateTime":"2026-12-19T19:42:00.000Z",
               "exifInfo":{"exifImageWidth":4032,"exifImageHeight":3024},"duration":"0:00:00.00000"},
              {"id":"v1","type":"VIDEO","originalFileName":"VID_0311.mov","width":1920,"height":1080,"localDateTime":"2026-12-18T10:00:00.000Z",
               "duration":"0:00:42.500000"},
              {"id":"o1","type":"AUDIO","originalFileName":"memo.m4a"}]}}
            """);

        var read = ImmichJson.Album(album.RootElement)!;
        var items = ImmichJson.Items(search.RootElement)!;

        Assert.Equal(new ImmichAlbum("a1", "Siège", 134, new DateTimeOffset(2026, 12, 19, 18, 42, 0, TimeSpan.Zero), "p1"), read);
        Assert.Equal(2, items.Count);
        Assert.Equal(new ImmichItem("p1", ImmichItemKind.Photo, "IMG_4118.HEIC", 4032, 3024, new DateTime(2026, 12, 19, 19, 42, 0), TimeSpan.Zero), items[0]);
        Assert.Equal(ImmichItemKind.Video, items[1].Kind);
        Assert.Equal(TimeSpan.FromSeconds(42.5), items[1].Duration);
    }

    [Theory]
    [InlineData("IMG_4118.HEIC", "image/jpeg", false, "IMG_4118.jpg")]
    [InlineData("scan.png", "image/webp", false, "scan.webp")]
    [InlineData("VID_0311.mov", "video/quicktime", true, "VID_0311.mov")]
    [InlineData("", "image/jpeg", false, "Immich.jpg")]
    public void A_copy_is_named_after_the_file_in_Immich_with_the_extension_of_what_arrives(string name, string type, bool video, string kept)
    {
        var item = new ImmichItem("i", video ? ImmichItemKind.Video : ImmichItemKind.Photo, name, 1, 1, DateTime.MinValue, TimeSpan.Zero);

        Assert.Equal(kept, ImmichCopier.Name(item, type, video));
    }
}
