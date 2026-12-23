using Linkivi.Playlists;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>The window of a slideshow read and checked (applications.md, rules 33 to 43), without a database.</summary>
public class SlideshowFormTests
{
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();
    private static readonly SlideshowSettings Saved = new() { Media = [new SlideshowMedia(A)] };

    private static SlideshowForm.Result Read(string application, IReadOnlyDictionary<Guid, int> lengths, params (string Key, string Value)[] fields) =>
        SlideshowForm.Read(
            key => fields.Where(f => f.Key == key).Select(f => f.Value).FirstOrDefault(),
            key => fields.Where(f => f.Key == key).Select(f => f.Value).ToList(),
            application,
            lengths,
            Saved);

    private static readonly IReadOnlyDictionary<Guid, int> Images = new Dictionary<Guid, int> { [A] = 0, [B] = 0 };
    private static readonly IReadOnlyDictionary<Guid, int> Videos = new Dictionary<Guid, int> { [A] = 43, [B] = 12 };

    [Fact]
    public void Images_keep_the_order_posted_and_last_the_same_time_each()
    {
        var read = Read(Applications.ImageSlides, Images, ("Media", B.ToString()), ("Media", A.ToString()), ("Seconds", "0:05"), ("Order", "random"), ("Transition", "slide"), ("Motion", "alternate"));

        Assert.Empty(read.Errors);
        Assert.Equal([B, A], read.Settings.Media.Select(m => m.MediaId));
        Assert.Equal(10, read.TotalSeconds);
        Assert.Equal(("random", "slide", "alternate"), (read.Settings.Order, read.Settings.Transition, read.Settings.Motion));
    }

    [Fact]
    public void A_media_listed_twice_or_unknown_counts_once_or_not_at_all()
    {
        var read = Read(Applications.ImageSlides, Images, ("Media", A.ToString()), ("Media", A.ToString()), ("Media", Guid.NewGuid().ToString()), ("Media", "x"), ("Seconds", "10"));

        Assert.Equal([A], read.Settings.Media.Select(m => m.MediaId));
    }

    [Fact]
    public void Each_image_keeps_its_own_point_to_keep()
    {
        var read = Read(Applications.ImageSlides, Images, ("Media", A.ToString()), ("Media", B.ToString()), ("Seconds", "10"), ($"FocusX.{A}", "20"), ($"FocusY.{A}", "130"));

        Assert.Equal([(20, 100), (50, 50)], read.Settings.Media.Select(m => (m.FocusX, m.FocusY)));
    }

    [Fact]
    public void A_slideshow_needs_media_and_a_duration_between_the_limits()
    {
        var none = Read(Applications.ImageSlides, Images, ("Seconds", "10"));
        var zero = Read(Applications.ImageSlides, Images, ("Media", A.ToString()), ("Seconds", "0"));

        Assert.Equal(ContentError.NoMedia, none.Errors["Media"]);
        Assert.Equal(ContentError.DurationInvalid, zero.Errors["Seconds"]);
    }

    [Fact]
    public void A_slideshow_longer_than_an_hour_is_refused()
    {
        var read = Read(Applications.ImageSlides, Images, ("Media", A.ToString()), ("Media", B.ToString()), ("Seconds", "31:00"));

        Assert.Equal(ContentError.SlideshowTooLong, read.Errors["Total"]);
    }

    [Fact]
    public void Videos_last_the_sum_of_their_extracts_and_a_whole_video_stores_none()
    {
        var read = Read(
            Applications.VideoSlides, Videos, ("Media", A.ToString()), ("Media", B.ToString()),
            ($"Start.{A}", "0:05"), ($"End.{A}", "0:20"), ($"Start.{B}", "0:00"), ($"End.{B}", "0:12"), ("Sound", "on"), ("Volume", "40"), ("Transition", "fade-black"));

        Assert.Empty(read.Errors);
        Assert.Equal(27, read.TotalSeconds);
        Assert.Equal([(5, 20, 15), (null, null, 12)], read.Settings.Media.Select(m => (m.Start, m.End, m.Seconds)));
        Assert.Equal((40, "fade-black"), (read.Settings.Volume, read.Settings.Transition));
    }

    [Theory]
    [InlineData("0:20", "0:20")]
    [InlineData("0:00", "0:44")]
    [InlineData("0:30", "0:10")]
    [InlineData("a", "0:10")]
    public void An_extract_that_is_empty_or_past_the_end_of_its_video_is_refused(string start, string end)
    {
        var read = Read(Applications.VideoSlides, Videos, ("Media", A.ToString()), ($"Start.{A}", start), ($"End.{A}", end));

        Assert.Equal(ContentError.ExtractInvalid, read.Errors[$"Extract.{A}"]);
    }

    [Theory]
    [InlineData("slow", "slow")]
    [InlineData("fast", "fast")]
    [InlineData("normal", "normal")]
    [InlineData("later", "normal")]
    [InlineData(null, "normal")]
    public void The_speed_of_the_transition_is_slow_fast_or_normal(string? posted, string kept)
    {
        var read = Read(Applications.VideoSlides, Videos, ("Media", A.ToString()), ("Transition", "none"), ("TransitionSpeed", posted ?? ""));

        Assert.Equal((null, kept), (read.Settings.Transition, read.Settings.TransitionSpeed));
    }

    [Fact]
    public void A_transition_of_the_other_application_is_ignored()
    {
        var images = Read(Applications.ImageSlides, Images, ("Media", A.ToString()), ("Seconds", "10"), ("Transition", "fade-black"), ("Sound", "on"), ("Volume", "50"));
        var videos = Read(Applications.VideoSlides, Videos, ("Media", A.ToString()), ($"Start.{A}", "0:00"), ($"End.{A}", "0:43"), ("Transition", "slide"), ("Motion", "zoom-in"));

        Assert.Equal((null, 0), (images.Settings.Transition, images.Settings.Volume));
        Assert.Equal((null, "none"), (videos.Settings.Transition, videos.Settings.Motion));
    }

    [Fact]
    public void Each_image_follows_the_slideshow_until_it_has_its_own_duration_motion_and_framing()
    {
        var read = Read(
            Applications.ImageSlides, Images, ("Media", A.ToString()), ("Media", B.ToString()), ("Seconds", "0:05"), ("Motion", "alternate"),
            ($"Own.{A}", "seconds"), ($"Seconds.{A}", "0:20"), ($"Own.{A}", "motion"), ($"Motion.{A}", "zoom-out"),
            ($"Own.{A}", "fit"), ($"Fit.{A}", "fill"), ($"Seconds.{B}", "0:40"), ($"Motion.{B}", "zoom-in"), ($"Fit.{B}", "fill"));

        Assert.Empty(read.Errors);
        var (a, b) = (read.Settings.Media[0], read.Settings.Media[1]);
        Assert.Equal((20, "zoom-out", "fill"), (a.Duration, a.Motion, a.Fit));
        Assert.Equal(((int?)null, (string?)null, (string?)null), (b.Duration, b.Motion, b.Fit));
        Assert.Equal(25, read.TotalSeconds);
        Assert.Equal(["zoom-out", "zoom-out"], read.Settings.Media.Select((m, i) => read.Settings.MotionOf(m, i)));
    }

    [Fact]
    public void Each_video_has_its_plays_its_own_sound_and_days_of_its_own()
    {
        var read = Read(
            Applications.VideoSlides, Videos, ("Media", A.ToString()), ("Media", B.ToString()), ("Sound", "on"), ("Volume", "40"),
            ($"Start.{A}", "0:05"), ($"End.{A}", "0:15"), ($"Plays.{A}", "3"), ($"Own.{A}", "sound"),
            ($"Period.{A}", "on"), ($"From.{A}", "1.12.2026"), ($"To.{A}", "24.12.2026"),
            ($"Start.{B}", "0:00"), ($"End.{B}", "0:12"), ($"Sound.{B}", "on"), ($"Volume.{B}", "90"));

        Assert.Empty(read.Errors);
        var (a, b) = (read.Settings.Media[0], read.Settings.Media[1]);
        Assert.Equal((3, (int?)0, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 24)), (a.Plays, a.Volume, a.From!.Value, a.To!.Value));
        Assert.Equal((1, (int?)null), (b.Plays, b.Volume));
        Assert.Equal([0, 40], read.Settings.Media.Select(read.Settings.VolumeOf));
        Assert.Equal(42, read.TotalSeconds);
    }

    [Fact]
    public void A_setting_of_a_media_refused_is_told_under_its_field_and_media()
    {
        var read = Read(
            Applications.ImageSlides, Images, ("Media", A.ToString()), ("Seconds", "0:05"),
            ($"Own.{A}", "seconds"), ($"Seconds.{A}", "0"), ($"Own.{A}", "fit"), ($"Fit.{A}", "whole"), ($"Background.{A}", "color"), ($"Color.{A}", "bleu"),
            ($"Period.{A}", "on"), ($"From.{A}", "24.12.2026"), ($"To.{A}", "1.12.2026"));
        var plays = Read(Applications.VideoSlides, Videos, ("Media", A.ToString()), ($"Start.{A}", "0:00"), ($"End.{A}", "0:10"), ($"Plays.{A}", "11"));

        Assert.Equal(ContentError.DurationInvalid, read.Errors[$"Seconds.{A}"]);
        Assert.Equal(ContentError.ColorInvalid, read.Errors[$"Color.{A}"]);
        Assert.Equal(ContentError.PeriodInverted, read.Errors[$"Period.{A}"]);
        Assert.Equal(ContentError.PlaysInvalid, plays.Errors[$"Plays.{A}"]);
    }

    [Fact]
    public void A_media_is_shown_only_on_the_days_of_the_slideshow_and_its_own()
    {
        var slides = new SlideshowSettings { From = new DateOnly(2026, 12, 1), To = new DateOnly(2026, 12, 31) };

        Assert.Equal((new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 31)), slides.PeriodOf(new SlideshowMedia(A) { From = new DateOnly(2026, 12, 10) }));
        Assert.Equal((new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 20)), slides.PeriodOf(new SlideshowMedia(A) { From = new DateOnly(2026, 11, 1), To = new DateOnly(2026, 12, 20) }));
        Assert.Equal(((DateOnly?)null, (DateOnly?)null), new SlideshowSettings().PeriodOf(new SlideshowMedia(A)));
    }
}
