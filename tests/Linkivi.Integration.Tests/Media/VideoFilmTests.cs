using System.Diagnostics;
using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Media.Storage;
using Linkivi.Media.Videos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SkiaSharp;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Media;

/// <summary>The images of a video for the bar of the clip (spec applications.md, rule 4 bis; medias.md, rule 11; ADR 0018).</summary>
public class VideoFilmTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";

    [Fact]
    public void The_pictures_are_taken_in_the_middle_of_ten_equal_parts_cut_at_their_centre_and_kept_in_order()
    {
        var wide = Bands(320, 180, horizontal: true, SKColors.Red, SKColors.Lime, SKColors.Red);
        var upright = Bands(90, 160, horizontal: false, SKColors.Red, SKColors.Blue, SKColors.Red);
        var film = VideoFilm.Assemble([.. Enumerable.Repeat(wide, 5), .. Enumerable.Repeat(upright, 5)]);
        using var decoded = SKBitmap.Decode(film);

        Assert.Equal([3.05, 9.15, 15.25, 21.35, 27.45, 33.55, 39.65, 45.75, 51.85, 57.95], VideoFilm.Moments(61));
        Assert.Equal((600, 100), (decoded.Width, decoded.Height));
        Assert.True(Near(decoded.GetPixel(30, 50), SKColors.Lime));
        Assert.True(Near(decoded.GetPixel(124, 50), SKColors.Lime));
        Assert.True(Near(decoded.GetPixel(270, 50), SKColors.Lime));
        Assert.True(Near(decoded.GetPixel(330, 50), SKColors.Blue));
        Assert.True(Near(decoded.GetPixel(570, 50), SKColors.Blue));
        Assert.Null(VideoFilm.Assemble([Png(10, 10), [1, 2, 3]]));
    }

    [Fact]
    public async Task A_video_whose_film_cannot_be_made_is_ready_all_the_same_with_the_gradient()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        await ImportAsync(owner, ("Visite.mp4", FakeVideo("duration=61 nofilm")));
        var id = await InMediaAsync(host, horizon, db => db.Items.Select(i => i.Id).SingleAsync(TestContext.Current.CancellationToken));

        var video = await ConvertedAsync(host, horizon, id);
        var film = await owner.GetAsync(new Uri($"/media/{id}/film", UriKind.Relative), TestContext.Current.CancellationToken);
        var thumbnail = await owner.GetAsync(new Uri($"/media/{id}/thumbnail", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(Linkivi.Media.MediaState.Ready, video.State);
        Assert.Equal(HttpStatusCode.NotFound, film.StatusCode);
        Assert.Equal(HttpStatusCode.OK, thumbnail.StatusCode);
    }

    [Fact]
    public async Task A_file_written_again_after_a_stop_replaces_the_first()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await using var scope = host.Request();
        var storage = scope.ServiceProvider.GetRequiredService<IMediaStorage>();
        var key = StorageKeys.Thumbnail(Guid.NewGuid(), Guid.NewGuid());

        await storage.WriteAsync(key, new MemoryStream([1]), TestContext.Current.CancellationToken);
        await storage.WriteAsync(key, new MemoryStream([2, 2]), TestContext.Current.CancellationToken);

        Assert.Equal([2, 2], await File.ReadAllBytesAsync(storage.LocalFile(key)!, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Ffmpeg_gives_the_pictures_of_a_real_video()
    {
        var folder = Directory.CreateTempSubdirectory("linkivi-film").FullName;
        try
        {
            var path = Path.Combine(folder, "film.mp4");
            using (var ffmpeg = Process.Start(new ProcessStartInfo("ffmpeg", ["-y", "-loglevel", "error", "-f", "lavfi", "-i", "testsrc2=size=640x360:rate=25", "-t", "3", "-pix_fmt", "yuv420p", path])))
            {
                await ffmpeg!.WaitForExitAsync(TestContext.Current.CancellationToken);
            }

            var converter = new FfmpegVideoConverter(Options.Create(new MediaOptions()));
            var pictures = new List<byte[]>();
            foreach (var moment in VideoFilm.Moments(3))
            {
                pictures.Add(await converter.FrameAsync(path, moment, TestContext.Current.CancellationToken));
            }

            using var film = SKBitmap.Decode(VideoFilm.Assemble(pictures));
            Assert.Equal((600, 100), (film.Width, film.Height));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_converted_video_has_its_film_for_its_organization_only_made_again_when_missing_and_deleted_with_it()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await host.VerifiedAccountAsync(Paul, "Atlas");
        var owner = await host.SignedInClientAsync(Owner);
        var other = await host.SignedInClientAsync(Paul);
        await ImportAsync(owner, ("Visite.mp4", FakeVideo("duration=61")));
        var id = await InMediaAsync(host, horizon, db => db.Items.Select(i => i.Id).SingleAsync(TestContext.Current.CancellationToken));
        await ConvertedAsync(host, horizon, id);
        var key = StorageKeys.Film(horizon, id);
        var file = Path.Combine(host.MediaRoot, key);

        var film = await owner.GetAsync(new Uri($"/media/{id}/film", UriKind.Relative), TestContext.Current.CancellationToken);
        var foreign = await other.GetAsync(new Uri($"/media/{id}/film", UriKind.Relative), TestContext.Current.CancellationToken);
        File.Delete(file);
        var missing = await owner.GetAsync(new Uri($"/media/{id}/film", UriKind.Relative), TestContext.Current.CancellationToken);
        await using (var scope = host.Request())
        {
            var catchUp = scope.ServiceProvider.GetServices<IHostedService>().OfType<VideoFilmCatchUp>().Single();
            await catchUp.StartAsync(TestContext.Current.CancellationToken);
            await catchUp.ExecuteTask!;
        }

        var remade = File.Exists(file);
        await PostAsync(owner, $"/media?delete={id}", "delete-media");

        Assert.Equal(HttpStatusCode.OK, film.StatusCode);
        Assert.Equal("image/jpeg", film.Content.Headers.ContentType?.MediaType);
        using (var picture = SKBitmap.Decode(await film.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)))
        {
            Assert.Equal((600, 100), (picture.Width, picture.Height));
        }

        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.True(remade);
        Assert.False(File.Exists(file));
    }

    private static byte[] Bands(int width, int height, bool horizontal, SKColor outer, SKColor middle, SKColor last)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint())
        {
            var third = (horizontal ? width : height) / 3f;
            foreach (var (color, from) in new[] { (outer, 0f), (middle, third), (last, 2 * third) })
            {
                paint.Color = color;
                canvas.DrawRect(horizontal ? SKRect.Create(from, 0, third + 1, height) : SKRect.Create(0, from, width, third + 1), paint);
            }

        }

        using var image = SKImage.FromBitmap(bitmap);
        return image.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }

    private static bool Near(SKColor actual, SKColor expected) =>
        Math.Abs(actual.Red - expected.Red) < 40 && Math.Abs(actual.Green - expected.Green) < 40 && Math.Abs(actual.Blue - expected.Blue) < 40;
}
