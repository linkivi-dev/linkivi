using Linkivi.Playlists;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>The window of a Météo content read and checked (applications.md, rules 71 and 72), without a database.</summary>
public class WeatherFormTests
{
    private static WeatherForm.Result Read(params (string Key, string Value)[] fields) =>
        WeatherForm.Read(key => fields.Where(f => f.Key == key).Select(f => f.Value).FirstOrDefault(), new WeatherSettings(), WeatherSettings.DefaultSeconds);

    private static readonly (string Key, string Value)[] Lausanne = [("Location", "Lausanne"), ("Region", "Vaud, Suisse"), ("Latitude", "46.521812345"), ("Longitude", "6.6327")];

    [Fact]
    public void A_place_is_kept_to_4_decimals_with_the_settings_chosen()
    {
        var read = Read([.. Lausanne, ("Duration", "0:20"), ("Presentation", "today"), ("Humidity", "on"), ("Unit", "f"), ("Look", "color")]);

        Assert.Empty(read.Errors);
        Assert.Equal(20, read.DurationSeconds);
        Assert.Equal(("Lausanne", "Vaud, Suisse", 46.5218, 6.6327), (read.Settings.Location, read.Settings.Region, read.Settings.Latitude, read.Settings.Longitude));
        Assert.Equal((WeatherSettings.Today, false, false, true, false, "f", "color"),
            (read.Settings.Presentation, read.Settings.ShowWind, read.Settings.ShowRain, read.Settings.ShowHumidity, read.Settings.ShowTime, read.Settings.Unit, read.Settings.Look));
        Assert.Equal("46.52_6.63", read.Settings.Place!.Key);
    }

    [Fact]
    public void Without_a_place_or_with_a_wrong_one_saving_is_refused()
    {
        Assert.Equal(ContentError.PlaceMissing, Read(("Duration", "0:15")).Errors["Place"]);
        Assert.Equal(ContentError.PlaceMissing, Read(("Location", "Lausanne"), ("Latitude", "95"), ("Longitude", "6"), ("Duration", "0:15")).Errors["Place"]);
        Assert.Equal(ContentError.PlaceMissing, Read(("Location", " "), ("Latitude", "46.5"), ("Longitude", "6.6"), ("Duration", "0:15")).Errors["Place"]);
    }

    [Fact]
    public void A_wrong_duration_a_long_name_or_an_unknown_choice_is_told_or_read_as_the_default()
    {
        var read = Read([.. Lausanne, ("Duration", "0:00"), ("Name", new string('a', 61)), ("Presentation", "week"), ("Unit", "k"), ("Look", "pink")]);

        Assert.Equal(ContentError.DurationInvalid, read.Errors["Duration"]);
        Assert.Equal(ContentError.NameTooLong, read.Errors["Name"]);
        Assert.Equal((WeatherSettings.Days, WeatherSettings.Celsius, "dark"), (read.Settings.Presentation, read.Settings.Unit, read.Settings.Look));
    }
}
