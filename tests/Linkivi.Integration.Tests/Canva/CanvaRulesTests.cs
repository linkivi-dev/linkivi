using Linkivi.Canva.Contracts;
using Linkivi.Playlists;
using Linkivi.Playlists.Pages;

namespace Linkivi.Integration.Tests.Canva;

/// <summary>The rules of a Canva content without a database (applications.md, rules 88 to 90): duration, limits, shape, progress, as a slideshow.</summary>
public class CanvaRulesTests
{
    private static readonly Guid[] Pages = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];

    [Fact]
    public void A_content_lasts_its_pages_each_for_their_duration_and_a_video_its_length_times_its_plays()
    {
        Assert.Equal(60, new CanvaSettings { PageCount = 6 }.TotalSeconds);
        Assert.Equal(15, new CanvaSettings { PageCount = 6, Pages = Pages, SecondsPerPage = 5 }.TotalSeconds);
        Assert.Equal(90, new CanvaSettings { IsVideo = true, VideoSeconds = 45, Plays = 2 }.TotalSeconds);
    }

    [Fact]
    public void More_than_100_pages_or_60_minutes_is_refused_a_video_is_not_counted_in_pages()
    {
        Assert.Null(CanvaEditor.Refusal(new CanvaSettings { PageCount = 100 }));
        Assert.Equal(CanvaAddOutcome.TooMany, CanvaEditor.Refusal(new CanvaSettings { PageCount = 101 }));
        Assert.Equal(CanvaAddOutcome.TooLong, CanvaEditor.Refusal(new CanvaSettings { PageCount = 61, SecondsPerPage = 60 }));
        Assert.Null(CanvaEditor.Refusal(new CanvaSettings { IsVideo = true, PageCount = 1, VideoSeconds = 3600 }));
    }

    [Fact]
    public void The_pages_play_as_a_slideshow_whole_on_a_blurred_background_a_video_once_muted_on_black()
    {
        var slides = new CanvaSettings { Pages = Pages, SecondsPerPage = 8, Title = "Accueil" }.AsSlideshow();
        var video = new CanvaSettings { IsVideo = true, Pages = [Pages[0]], VideoSeconds = 30, Plays = 3 }.AsSlideshow();

        Assert.Equal(Pages, slides.Media.Select(m => m.MediaId));
        Assert.Equal((8, SlideshowSettings.Fade, ContentSettings.Blur, ContentSettings.Whole, "Accueil"),
            (slides.SecondsPerImage, slides.TransitionFor(Applications.ImageSlides), slides.BackgroundFor(Applications.ImageSlides), slides.Fit, slides.Name));
        var clip = Assert.Single(video.Media);
        Assert.Equal((30, 3, 0, ContentSettings.Black), (clip.Seconds, clip.Plays, video.Volume, video.BackgroundFor(Applications.VideoSlides)));
        Assert.Equal(90, video.TotalSeconds(Applications.VideoSlides));
    }

    [Theory]
    [InlineData(1080, 1920, PreviewFormats.Landscape, "WarnPortrait")]
    [InlineData(1080, 1080, PreviewFormats.Landscape, "WarnSquare")]
    [InlineData(1920, 1080, PreviewFormats.Portrait, "WarnLandscape")]
    [InlineData(1920, 1080, PreviewFormats.Landscape, null)]
    [InlineData(1080, 1920, PreviewFormats.Portrait, null)]
    [InlineData(1080, 1920, PreviewFormats.Both, null)]
    [InlineData(0, 0, PreviewFormats.Landscape, null)]
    public void A_design_of_another_shape_than_the_screens_is_flagged_never_refused(int width, int height, PreviewFormats screens, string? warning) =>
        Assert.Equal(warning, CanvaShapes.Warning(new CanvaDesign("d", "Accueil", CanvaDesignKind.Other, 1, width, height, null), screens));

    [Fact]
    public void While_the_export_runs_the_row_says_which_page_is_prepared()
    {
        var waiting = new CanvaSettings { PageCount = 6 };
        CanvaExportView Export(CanvaExportState state, int done) =>
            new(Guid.NewGuid(), "d", state, done, 6, [], false, 0, null, CanvaExportProblem.None);

        Assert.Equal((1, 6), CanvaBadges.Progress(waiting, Export(CanvaExportState.Waiting, 0)));
        Assert.Equal((3, 6), CanvaBadges.Progress(waiting, Export(CanvaExportState.Running, 2)));
        Assert.Equal((6, 6), CanvaBadges.Progress(waiting, Export(CanvaExportState.Running, 6)));
        Assert.Null(CanvaBadges.Progress(waiting, Export(CanvaExportState.Failed, 2)));
        Assert.Null(CanvaBadges.Progress(waiting with { ExportedAt = DateTimeOffset.UnixEpoch }, Export(CanvaExportState.Running, 2)));
    }
}
