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
        static CanvaState Export(CanvaExportState state, int done) =>
            new(new(Guid.NewGuid(), "d", state, done, 6, [], false, 0, null, CanvaExportProblem.None), null, null, CanvaReach.Ready);

        Assert.Equal(("BadgePreparing", 1, 6), CanvaBadges.Progress(waiting, Export(CanvaExportState.Waiting, 0)));
        Assert.Equal(("BadgePreparing", 3, 6), CanvaBadges.Progress(waiting, Export(CanvaExportState.Running, 2)));
        Assert.Equal(("BadgePreparing", 6, 6), CanvaBadges.Progress(waiting, Export(CanvaExportState.Running, 6)));
        Assert.Null(CanvaBadges.Progress(waiting, Export(CanvaExportState.Failed, 2)));
        Assert.Null(CanvaBadges.Progress(waiting with { ExportedAt = DateTimeOffset.UnixEpoch }, Export(CanvaExportState.Running, 2)));
    }

    [Fact]
    public void Pages_chosen_play_alone_in_order_and_a_page_gone_from_the_design_leaves_the_choice_at_the_update()
    {
        var chosen = new CanvaSettings { Pages = Pages, AllPages = false, Chosen = [3, 1], SecondsPerPage = 10 };
        var smaller = new CanvaExportView(Guid.NewGuid(), "d", CanvaExportState.Done, 2, 2, Pages[..2], false, 0, DateTimeOffset.UnixEpoch, CanvaExportProblem.None);
        var joined = CanvaJoin.Joined(chosen with { UpdateId = smaller.Id }, smaller);
        var nothingLeft = CanvaJoin.Joined(chosen with { Chosen = [3] }, smaller);

        Assert.Equal([Pages[0], Pages[2]], chosen.Played);
        Assert.Equal((2, 20), (chosen.PlayedCount, chosen.TotalSeconds));
        Assert.Equal((false, "1", null, 1), (joined.AllPages, string.Join(",", joined.Chosen), joined.UpdateId, joined.PlayedCount));
        Assert.Equal((true, 2), (nothingLeft.AllPages, nothingLeft.PlayedCount));
    }

    [Fact]
    public void A_design_changed_after_its_export_is_flagged_unless_it_is_gone_or_being_updated()
    {
        var exported = new CanvaSettings { DesignId = "d", DesignUpdatedAt = DateTimeOffset.UnixEpoch, ExportedAt = DateTimeOffset.UnixEpoch };
        static CanvaState Said(DateTimeOffset? at, bool gone) => new(null, null, new CanvaDesignCheck("d", at, gone), CanvaReach.Ready);
        var later = DateTimeOffset.UnixEpoch.AddDays(1);

        Assert.True(Said(later, false).Changed(exported));
        Assert.False(Said(DateTimeOffset.UnixEpoch, false).Changed(exported));
        Assert.False(Said(later, true).Changed(exported));
        Assert.False(Said(later, false).Changed(exported with { DesignUpdatedAt = null }));
    }

    [Fact]
    public void The_window_reads_the_pages_chosen_and_refuses_none_or_more_than_60_minutes()
    {
        var current = new CanvaSettings { Pages = Pages, SecondsPerPage = 10 };
        CanvaForm.Result Read(params (string Key, string Value)[] fields) => CanvaForm.Read(
            key => fields.Where(f => f.Key == key).Select(f => f.Value).FirstOrDefault(),
            key => fields.Where(f => f.Key == key).Select(f => f.Value).ToList(), current);

        var some = Read(("Pages", "some"), ("Page", "2"), ("Page", "7"), ("Page", "x"), ("Seconds", "0:30"));
        var all = Read(("Pages", "all"), ("Page", "2"), ("Seconds", "0:10"));

        Assert.Empty(some.Errors);
        Assert.Equal((false, "2", 30), (some.Settings.AllPages, string.Join(",", some.Settings.Chosen), some.Settings.TotalSeconds));
        Assert.Equal((true, 0), (all.Settings.AllPages, all.Settings.Chosen.Count));
        Assert.Equal(ContentError.NoPage, Read(("Pages", "some"), ("Seconds", "0:10")).Errors["Pages"]);
        Assert.Equal(ContentError.PagesTooLong, Read(("Seconds", "20:01")).Errors["Total"]);
    }
}
