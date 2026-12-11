using System.Net;
using System.Net.Http.Headers;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Media;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Media;

/// <summary>Spec medias.md, rule 11: videos imported with the images, converted in the background, with the fake converter.</summary>
public class MediaVideoTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task A_video_is_imported_with_an_image_converted_in_the_background_then_shown_with_its_length()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);

        var page = await TextAsync(await ImportAsync(owner, ("Présentation.mov", [0, 0, 0, 0x14, .. "ftypqt  "u8.ToArray(), .. FakeVideo("duration=134.2 width=1080 height=1920 wait=3000")]), ("Façade.png", Png(64, 40))));
        var id = await InMediaAsync(host, horizon, db => db.Items.Where(i => i.Name == "Présentation").Select(i => i.Id).SingleAsync(TestContext.Current.CancellationToken));
        var converting = await PageAsync(owner, "/media");
        var state = await owner.GetStringAsync(new Uri($"/media/{id}/state", UriKind.Relative), TestContext.Current.CancellationToken);
        var video = await ConvertedAsync(host, horizon, id);
        var videos = await PageAsync(owner, "/media?type=video");
        var images = await PageAsync(owner, "/media?type=image");
        var window = await PageAsync(owner, $"/media?open={id}");
        var thumbnail = await owner.GetAsync(new Uri($"/media/{id}/thumbnail", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Contains("2 fichiers importés.", page, StringComparison.Ordinal);
        Assert.Contains("Les vidéos sont converties pour les écrans", page, StringComparison.Ordinal);
        Assert.Contains("Pas encore utilisable · conversion en cours", converting, StringComparison.Ordinal);
        Assert.Contains("\"state\":\"converting\"", state, StringComparison.Ordinal);
        Assert.Equal(MediaState.Ready, video.State);
        Assert.Equal((MediaKind.Video, "video/mp4", ".mp4", "MOV", 1080, 1920, 134.2), (video.Kind, video.ContentType, video.Extension, video.SourceFormat, video.Width, video.Height, video.Duration));
        Assert.True(video.Size > 0);
        Assert.Contains("1 sur 2 médias", videos, StringComparison.Ordinal);
        Assert.Contains("2:15 · 1080 × 1920", videos, StringComparison.Ordinal);
        Assert.DoesNotContain("Façade", videos, StringComparison.Ordinal);
        Assert.Contains("Façade", images, StringComparison.Ordinal);
        Assert.DoesNotContain("Présentation", images, StringComparison.Ordinal);
        Assert.Contains("Vidéo MP4 (H.264), son conservé", window, StringComparison.Ordinal);
        Assert.Contains("fichier d'origine : MOV", window, StringComparison.Ordinal);
        Assert.Contains($"<video src=\"/media/{id}\"", window, StringComparison.Ordinal);
        Assert.Equal("image/jpeg", thumbnail.Content.Headers.ContentType?.MediaType);
        Assert.Empty(Directory.GetFiles(Path.Combine(host.MediaRoot, ".work")));
    }

    [Fact]
    public async Task A_video_is_read_in_pieces_and_not_before_it_is_converted()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        await ImportAsync(owner, ("Visite.mp4", FakeVideo("wait=3000")));
        var id = await InMediaAsync(host, horizon, db => db.Items.Select(i => i.Id).SingleAsync(TestContext.Current.CancellationToken));

        var early = await owner.GetAsync(new Uri($"/media/{id}", UriKind.Relative), TestContext.Current.CancellationToken);
        await ConvertedAsync(host, horizon, id);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"/media/{id}", UriKind.Relative));
        request.Headers.Range = new RangeHeaderValue(0, 9);
        var piece = await owner.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, early.StatusCode);
        Assert.Equal(HttpStatusCode.PartialContent, piece.StatusCode);
        Assert.Equal(10, (await piece.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)).Length);
        Assert.Equal("video/mp4", piece.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Unreadable_or_too_long_videos_are_refused_and_a_failed_conversion_says_so()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);

        var page = await TextAsync(await ImportAsync(
            owner,
            ("Abîmée.mp4", FakeVideo("unreadable")),
            ("Conférence.mkv", [0x1A, 0x45, 0xDF, 0xA3, .. FakeVideo("duration=7300")]),
            ("Cassée.mp4", FakeVideo("broken"))));
        var broken = await InMediaAsync(host, horizon, db => db.Items.Select(i => i.Id).SingleAsync(TestContext.Current.CancellationToken));
        var failed = await ConvertedAsync(host, horizon, broken);
        var library = await PageAsync(owner, "/media");
        var window = await PageAsync(owner, $"/media?open={broken}");
        var deleted = await PostAsync(owner, $"/media?delete={broken}", "delete-media");

        Assert.Contains("1 fichier importé, 2 refusé(s).", page, StringComparison.Ordinal);
        Assert.Contains("Fichier illisible", page, StringComparison.Ordinal);
        Assert.Contains("Vidéo de plus de 2 heures", page, StringComparison.Ordinal);
        Assert.Equal(MediaState.Failed, failed.State);
        Assert.Contains("Conversion impossible", library, StringComparison.Ordinal);
        Assert.Contains("Cette vidéo n'a pas pu être convertie. Supprimez-la", window, StringComparison.Ordinal);
        Assert.Equal("/media?done=Deleted", deleted.Headers.Location?.PathAndQuery);
        Assert.Empty(Directory.GetFiles(Path.Combine(host.MediaRoot, ".work")));
    }

    [Fact]
    public async Task A_video_deleted_while_it_is_converted_leaves_nothing_behind()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        await ImportAsync(owner, ("Longue.mp4", FakeVideo("wait=3000")));
        var id = await InMediaAsync(host, horizon, db => db.Items.Select(i => i.Id).SingleAsync(TestContext.Current.CancellationToken));

        var deleted = await PostAsync(owner, $"/media?delete={id}", "delete-media");
        for (var attempt = 0; attempt < 50 && Directory.GetFiles(Path.Combine(host.MediaRoot, ".work")).Length > 0; attempt++)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        Assert.Equal("/media?done=Deleted", deleted.Headers.Location?.PathAndQuery);
        Assert.Empty(Directory.GetFiles(Path.Combine(host.MediaRoot, ".work")));
        Assert.Empty(Directory.GetFiles(host.MediaRoot, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Without_ffmpeg_on_the_server_a_video_is_refused_with_its_reason_and_leaves_nothing_behind()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync(), ("Media:Converter", "Ffmpeg"), ("Media:Ffprobe", "/linkivi/missing/ffprobe"));
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);

        var response = await ImportAsync(owner, ("Visite.mp4", FakeVideo("duration=12")), ("Façade.png", Png(64, 40)));
        var page = await TextAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("1 fichier importé, 1 refusé(s).", page, StringComparison.Ordinal);
        Assert.Contains("Import des vidéos indisponible pour le moment", page, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(Path.Combine(host.MediaRoot, ".work")));
    }

    [Fact]
    public async Task At_start_the_files_left_by_cut_short_imports_are_dropped_after_an_hour()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var work = Directory.CreateDirectory(Path.Combine(host.MediaRoot, ".work")).FullName;
        var old = Path.Combine(work, $"{Guid.NewGuid():N}.source");
        var recent = Path.Combine(work, $"{Guid.NewGuid():N}.source");
        await File.WriteAllTextAsync(old, "abandoned", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(recent, "still arriving", TestContext.Current.CancellationToken);
        File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddHours(-2));

        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        for (var attempt = 0; attempt < 50 && File.Exists(old); attempt++)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        Assert.False(File.Exists(old));
        Assert.True(File.Exists(recent));
    }
}
