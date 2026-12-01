namespace Linkivi.Ui.Tests;

public class DurationTextTests
{
    [Theory]
    [InlineData("0:20", 20)]
    [InlineData("1:30", 90)]
    [InlineData("1:5", 65)]
    [InlineData(" 2:00 ", 120)]
    [InlineData("90", 90)]
    [InlineData("60:00", 3600)]
    [InlineData("0", 0)]
    public void A_duration_is_typed_as_minutes_and_seconds_or_as_seconds(string text, int expected)
    {
        Assert.True(DurationText.TryParse(text, out var seconds));
        Assert.Equal(expected, seconds);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-5")]
    [InlineData("1:75")]
    [InlineData("1:2:3")]
    [InlineData(":30")]
    [InlineData("1,5")]
    [InlineData("999999")]
    public void Anything_else_is_refused(string? text)
    {
        Assert.False(DurationText.TryParse(text, out _));
    }

    [Theory]
    [InlineData(1, "0:01")]
    [InlineData(20, "0:20")]
    [InlineData(90, "1:30")]
    [InlineData(3600, "60:00")]
    public void A_duration_is_shown_as_minutes_and_seconds(int seconds, string expected)
    {
        Assert.Equal(expected, DurationText.Format(seconds));
    }

    [Theory]
    [InlineData("Claire Martin", "CM")]
    [InlineData("Horizon SA", "HS")]
    [InlineData("Accueil", "A")]
    [InlineData("  léa   bernard dupont ", "LB")]
    [InlineData("", "")]
    public void Initials_take_the_first_letter_of_the_first_two_words(string name, string expected)
    {
        Assert.Equal(expected, Initials.Of(name));
    }
}
