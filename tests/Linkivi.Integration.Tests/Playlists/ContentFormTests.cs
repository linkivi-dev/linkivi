using Linkivi.Playlists;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>The window of a content read and checked (applications.md, rules 3 to 9 and 11), without a database.</summary>
public class ContentFormTests
{
    private static readonly ContentSettings Saved = new() { MediaId = Guid.NewGuid() };

    private static ContentForm.Result Image(params (string Key, string Value)[] fields) =>
        ContentForm.Read(Field(fields), Applications.Image, Saved, 0);

    private static ContentForm.Result Video(int length, params (string Key, string Value)[] fields) =>
        ContentForm.Read(Field(fields), Applications.Video, Saved, length);

    private static Func<string, string?> Field((string Key, string Value)[] fields) =>
        key => fields.Where(f => f.Key == key).Select(f => f.Value).FirstOrDefault();

    [Fact]
    public void An_image_left_as_it_is_keeps_every_default_and_its_media()
    {
        var read = Image(("Duration", "0:10"), ("Fit", "whole"), ("Background", "blur"), ("Motion", "none"));

        Assert.Empty(read.Errors);
        Assert.Equal(10, read.DurationSeconds);
        Assert.Equal(new ContentSettings { MediaId = Saved.MediaId }, read.Settings);
    }

    [Fact]
    public void An_image_fills_the_screen_around_a_point_zooms_and_has_its_own_name()
    {
        var read = Image(("Duration", "1:30"), ("Fit", "fill"), ("Background", "color"), ("Color", "zzz"), ("FocusX", "130"), ("FocusY", "20"), ("Motion", "zoom-in"), ("Name", "  Accueil  "));

        Assert.Empty(read.Errors);
        Assert.Equal((90, "fill", null, 100, 20, "zoom-in", "Accueil"), (read.DurationSeconds, read.Settings.Fit, read.Settings.Background, read.Settings.FocusX, read.Settings.FocusY, read.Settings.Motion, read.Settings.Name));
    }

    [Theory]
    [InlineData("#0b1f3a", "#0B1F3A")]
    [InlineData(" 7b5cc4 ", "#7B5CC4")]
    public void A_colour_code_is_written_in_capitals_with_its_hash(string typed, string kept)
    {
        var read = Image(("Duration", "10"), ("Background", "color"), ("Color", typed));

        Assert.Empty(read.Errors);
        Assert.Equal(("color", kept), (read.Settings.Background, read.Settings.BackgroundColor));
    }

    [Fact]
    public void Wrong_settings_are_each_refused_under_their_field()
    {
        var read = Image(("Duration", "60:01"), ("Background", "color"), ("Color", "#12"), ("Period", "on"), ("From", "31.12.2026"), ("To", "1.12.2026"), ("Name", new string('a', 61)));
        var badDate = Image(("Duration", "10"), ("Period", "on"), ("From", "32.12.2026"));

        Assert.Equal(ContentError.DurationInvalid, read.Errors["Duration"]);
        Assert.Equal(ContentError.ColorInvalid, read.Errors["Color"]);
        Assert.Equal(ContentError.PeriodInverted, read.Errors["Period"]);
        Assert.Equal(ContentError.NameTooLong, read.Errors["Name"]);
        Assert.Equal(ContentError.DateInvalid, badDate.Errors["Period"]);
    }

    [Theory]
    [InlineData("1.12.2026")]
    [InlineData("01/12/2026")]
    [InlineData("1-12-2026")]
    [InlineData("2026-12-01")]
    public void A_date_is_read_in_the_usual_ways(string typed)
    {
        var read = Image(("Duration", "10"), ("Period", "on"), ("From", typed));

        Assert.Empty(read.Errors);
        Assert.Equal((new DateOnly(2026, 12, 1), (DateOnly?)null), (read.Settings.From, read.Settings.To));
    }

    [Fact]
    public void A_period_switched_off_forgets_its_dates()
    {
        var read = ContentForm.Read(Field([("Duration", "10"), ("From", "1.12.2026")]), Applications.Image, Saved with { From = new DateOnly(2026, 1, 1) }, 0);

        Assert.Null(read.Settings.From);
    }

    [Fact]
    public void A_video_lasts_its_extract_times_its_plays_with_its_sound()
    {
        var read = Video(43, ("Start", "0:05"), ("End", "0:20"), ("Plays", "2"), ("Sound", "on"), ("Volume", "160"), ("Motion", "zoom-in"), ("Background", "black"));

        Assert.Empty(read.Errors);
        Assert.Equal((30, 5, (int?)20, 2, 100, "none", (string?)null), (read.DurationSeconds, read.Settings.Start, read.Settings.End, read.Settings.Plays, read.Settings.Volume, read.Settings.Motion, read.Settings.Background));
    }

    [Fact]
    public void The_whole_video_is_written_as_no_extract_and_without_sound_when_it_is_off()
    {
        var read = Video(43, ("Start", "0"), ("End", "0:43"), ("Plays", "1"), ("Volume", "80"));

        Assert.Equal((43, null, null, 0), (read.DurationSeconds, read.Settings.Start, read.Settings.End, read.Settings.Volume));
    }

    [Theory]
    [InlineData(43, "0:20", "0:20", "1", ContentError.ExtractInvalid)]
    [InlineData(43, "0:00", "0:44", "1", ContentError.ExtractInvalid)]
    [InlineData(43, "0:00", "abc", "1", ContentError.ExtractInvalid)]
    [InlineData(3000, "0:00", "40:00", "2", ContentError.VideoTooLong)]
    public void A_wrong_extract_or_a_content_over_60_minutes_is_refused(int length, string start, string end, string plays, ContentError error)
    {
        Assert.Equal(error, Video(length, ("Start", start), ("End", end), ("Plays", plays)).Errors["Extract"]);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("11")]
    [InlineData("deux")]
    public void Plays_go_from_1_to_10(string plays)
    {
        Assert.Equal(ContentError.PlaysInvalid, Video(43, ("Start", "0"), ("End", "0:10"), ("Plays", plays)).Errors["Plays"]);
    }

    [Fact]
    public void Filling_keeps_the_background_chosen_for_when_it_is_shown_whole_again()
    {
        var current = Saved with { Background = ContentSettings.Color, BackgroundColor = "#C8372D" };

        var read = ContentForm.Read(Field([("Duration", "10"), ("Fit", "fill"), ("Background", "blur")]), Applications.Image, current, 0);

        Assert.Equal(("fill", "color", "#C8372D"), (read.Settings.Fit, read.Settings.Background, read.Settings.BackgroundColor));
    }

    [Theory]
    [InlineData(43, null, null, 0, 43)]
    [InlineData(5000, null, null, 0, 3600)]
    [InlineData(43, 50, null, 42, 43)]
    [InlineData(43, 10, 5, 10, 11)]
    public void The_extract_stays_inside_the_video(int length, int? start, int? end, int expectedStart, int expectedEnd)
    {
        Assert.Equal((expectedStart, expectedEnd), (Saved with { Start = start, End = end }).ExtractOf(length));
    }
}
