using System.Text.Json;
using Linkivi.Google;
using Linkivi.Google.Contracts;
using Linkivi.Playlists;

namespace Linkivi.Integration.Tests.Google;

/// <summary>What Google Drive says of a file, and what a Google Drive content plays and lasts (applications.md, rules 130 to 130 quater).</summary>
public class GoogleDriveRulesTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 21, 16, 5, 0, TimeSpan.Zero);

    [Fact]
    public void Images_videos_and_PDFs_are_taken_with_their_weight_and_the_length_of_a_video()
    {
        using var video = JsonDocument.Parse("""{"size":"73400320","videoMediaMetadata":{"width":1920,"height":1080,"durationMillis":"42300"}}""");
        using var image = JsonDocument.Parse("{}");

        var film = DriveFormats.Read("v", "Visite", At, "video/quicktime", video.RootElement);
        var photo = DriveFormats.Read("i", "Façade", At, "image/webp", image.RootElement);

        Assert.Equal((GoogleFileKind.Drive, DriveForm.Video, ".mov", 73400320L, 42.3), (film.Kind, film.Form, film.Extension, film.Size, film.Seconds));
        Assert.Equal((DriveForm.Image, ".webp", 0L, 0d), (photo.Form, photo.Extension, photo.Size, photo.Seconds));
        Assert.All(IGoogleFiles.DriveTypes.Split(','), type => Assert.True(DriveFormats.Takes(type)));
        Assert.False(DriveFormats.Takes("application/zip"));
    }

    [Fact]
    public void The_images_and_the_pages_share_a_duration_the_videos_play_whole_and_what_is_unticked_is_left_out()
    {
        var settings = new GoogleDriveSettings
        {
            Files = [Image("a"), Video("v", 42), Pdf("p", 2), Image("b") with { Out = true }],
            SecondsPerImage = 10,
        };

        Assert.Equal([false, true, false, false], settings.Played.Select(p => p.Video));
        Assert.Equal((72, false, "a +3"), (settings.TotalSeconds, settings.TooMuch, settings.NameShown));
        Assert.True((settings with { Files = [Pdf("p", 60), Pdf("q", 41)] }).TooMuch);
        Assert.True((settings with { SecondsPerImage = 1800 }).TooMuch);
    }

    [Fact]
    public void The_window_gives_the_order_what_passes_and_what_leaves()
    {
        var saved = new GoogleDriveSettings { Files = [Image("a"), Video("v", 42), Pdf("p", 2)] };

        var read = Read(saved, [("File", "p"), ("File", "a"), ("File", "unknown"), ("Passes", "p"), ("Order", "random"), ("Seconds", "0:15"), ("Sound", "on"), ("Volume", "40")]);
        var none = Read(saved, [("File", "p"), ("Seconds", "0:15")]);
        var tooLong = Read(saved, [("File", "p"), ("Passes", "p"), ("Seconds", "50:00")]);

        Assert.Empty(read.Errors);
        Assert.Equal([("p", false), ("a", true)], read.Settings.Files.Select(f => (f.FileId, f.Out)));
        Assert.Equal(("random", 15, 40, 30), (read.Settings.Order, read.Settings.SecondsPerImage, read.Settings.Volume, read.Settings.TotalSeconds));
        Assert.Equal(ContentError.NoMedia, none.Errors["Files"]);
        Assert.Equal(ContentError.SlideshowTooLong, tooLong.Errors["Total"]);
    }

    [Fact]
    public void The_files_join_together_once_the_last_copy_ends_and_a_failed_one_keeps_what_it_showed()
    {
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        var settings = new GoogleDriveSettings { Files = [Image("a") with { UpdateId = first }, Pdf("p", 2) with { UpdateId = second }] };
        var page = Guid.NewGuid();
        var done = Copy(first, GoogleCopyState.Done, page);

        var waiting = GoogleDriveJoin.Joined(settings, Of(done, Copy(second, GoogleCopyState.Running)));
        var joined = GoogleDriveJoin.Joined(settings, Of(done, Copy(second, GoogleCopyState.Failed)))!;
        var failed = GoogleDriveJoin.Joined(settings, Of(Copy(first, GoogleCopyState.Failed), Copy(second, GoogleCopyState.Failed)));

        Assert.Null(waiting);
        Assert.Null(failed);
        Assert.Equal(page, Assert.Single(joined.Files[0].Pages));
        Assert.Null(joined.Files[0].UpdateId);
        Assert.Equal((2, second), (joined.Files[1].Pages.Count, joined.Files[1].UpdateId));
    }

    [Fact]
    public void An_update_that_makes_the_content_too_long_leaves_the_version_before_but_an_added_file_joins()
    {
        var copy = Guid.NewGuid();
        var update = new GoogleDriveSettings { Files = [Pdf("p", 2) with { UpdateId = copy }], SecondsPerImage = 60 };
        var added = new GoogleDriveSettings { Files = [Pdf("p", 2), new GoogleDriveFile { FileId = "q", Form = DriveForm.Pdf, CopyId = copy }], SecondsPerImage = 60 };
        var copies = Of(Copy(copy, GoogleCopyState.Done, [.. Enumerable.Range(0, 61).Select(_ => Guid.NewGuid())]));

        Assert.True(GoogleDriveJoin.Unfit(update, GoogleDriveJoin.Joined(update, copies)!));
        Assert.False(GoogleDriveJoin.Unfit(added, GoogleDriveJoin.Joined(added, copies)!));

        // A file never taken, such as a video over the offer, does not let the update through.
        var refused = Guid.NewGuid();
        var beside = update with { Files = [.. update.Files, new GoogleDriveFile { FileId = "v", Form = DriveForm.Video, CopyId = refused }] };
        copies[refused] = Copy(refused, GoogleCopyState.Failed);
        Assert.True(GoogleDriveJoin.Unfit(beside, GoogleDriveJoin.Joined(beside, copies)!));
    }

    [Fact]
    public void A_copy_done_long_ago_that_no_content_took_never_joins_since_its_media_are_gone()
    {
        var (old, failed) = (Copy(Guid.NewGuid(), GoogleCopyState.Done, Guid.NewGuid()), Copy(Guid.NewGuid(), GoogleCopyState.Failed));

        Assert.Equal([old.Id, failed.Id], GoogleDriveJoin.Kept(Of(old, failed), At.AddHours(22)).Keys);
        Assert.Equal([failed.Id], GoogleDriveJoin.Kept(Of(old, failed), At.AddHours(24)).Keys);
    }

    private static GoogleDriveForm.Result Read(GoogleDriveSettings saved, (string Key, string Value)[] posted) => GoogleDriveForm.Read(
        key => posted.Where(p => p.Key == key).Select(p => p.Value).FirstOrDefault(), key => posted.Where(p => p.Key == key).Select(p => p.Value).ToList(), saved);

    private static GoogleDriveFile Image(string id) => File(id, DriveForm.Image, 1);

    private static GoogleDriveFile Video(string id, int seconds) => File(id, DriveForm.Video, 1) with { Seconds = seconds };

    private static GoogleDriveFile Pdf(string id, int pages) => File(id, DriveForm.Pdf, pages);

    private static GoogleDriveFile File(string id, DriveForm form, int pages) =>
        new() { FileId = id, Name = id, Form = form, CopyId = Guid.NewGuid(), CopiedAt = At, FileUpdatedAt = At, Pages = [.. Enumerable.Range(0, pages).Select(_ => Guid.NewGuid())] };

    private static GoogleCopyView Copy(Guid id, GoogleCopyState state, params Guid[] pages) =>
        new(id, "f", state, pages.Length, pages, [], At, state == GoogleCopyState.Failed ? GoogleCopyProblem.Refused : GoogleCopyProblem.None, At);

    private static Dictionary<Guid, GoogleCopyView> Of(params GoogleCopyView[] copies) => copies.ToDictionary(c => c.Id);
}
