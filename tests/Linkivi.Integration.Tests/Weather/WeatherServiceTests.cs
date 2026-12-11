using System.Text;
using Linkivi.Weather;
using Linkivi.Weather.Contracts;

namespace Linkivi.Integration.Tests.Weather;

/// <summary>
/// The weather (applications.md, rules 64 to 70; ADR 0030): places found by name, forecasts kept per point and read again when due, a
/// source that breaks down, the days at the company's time, and MET Norway's answers read into 8 skies.
/// </summary>
public class WeatherServiceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly TimeZoneInfo Zurich = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");

    private readonly Clock clock = new();
    private readonly WeatherCache cache = new();
    private readonly FakeWeatherSource source;
    private readonly WeatherService weather;

    public WeatherServiceTests()
    {
        source = new FakeWeatherSource(clock);
        weather = new WeatherService(cache, source, source, clock);
    }

    [Fact]
    public async Task A_search_finds_places_with_their_region_or_says_why_not()
    {
        var found = await weather.SearchAsync("  saint-martin ", "fr", Ct);
        clock.Pass(TimeSpan.FromSeconds(2));
        var none = await weather.SearchAsync("Atlantide", "fr", Ct);
        clock.Pass(TimeSpan.FromSeconds(2));
        var down = await weather.SearchAsync(FakeWeatherSource.Down, "fr", Ct);
        var empty = await weather.SearchAsync("   ", "fr", Ct);
        var long_ = await weather.SearchAsync(new string('a', 81), "fr", Ct);

        Assert.Equal(PlaceSearchStatus.Found, found.Status);
        Assert.Equal(["Valais, Suisse", "Fribourg, Suisse", "Auvergne-Rhône-Alpes, France"], found.Places.Select(p => p.Region));
        Assert.Equal(PlaceSearchStatus.NotFound, none.Status);
        Assert.Equal(PlaceSearchStatus.Unreachable, down.Status);
        Assert.Equal(PlaceSearchStatus.Invalid, empty.Status);
        Assert.Equal(PlaceSearchStatus.Invalid, long_.Status);
    }

    [Fact]
    public async Task A_forecast_is_kept_per_point_and_read_again_once_due()
    {
        var first = await weather.ForecastAsync(46.5218, 6.6327, Zurich, Ct);
        var near = await weather.ForecastAsync(46.5249, 6.6301, Zurich, Ct);
        clock.Pass(TimeSpan.FromMinutes(29));
        await weather.ForecastAsync(46.52, 6.63, Zurich, Ct);
        var readsBefore = source.Reads;
        clock.Pass(TimeSpan.FromMinutes(2));
        var later = await weather.ForecastAsync(46.52, 6.63, Zurich, Ct);

        Assert.NotNull(first);
        Assert.Equal(first.ReadAt, near!.ReadAt);
        Assert.Equal(1, readsBefore);
        Assert.Equal(2, source.Reads);
        Assert.Equal(clock.GetUtcNow(), later!.ReadAt);
        Assert.Equal(WeatherDays.Count, later.Days.Count);
    }

    [Fact]
    public async Task A_point_without_forecast_gives_none_and_a_wrong_point_is_refused()
    {
        Assert.Null(await weather.ForecastAsync(0, 0, Zurich, Ct));
        Assert.Null(await weather.ForecastAsync(91, 6, Zurich, Ct));
        Assert.Null(await weather.ForecastAsync(46, double.NaN, Zurich, Ct));
        Assert.Equal(0, source.Reads);
    }

    [Fact]
    public async Task Failing_names_the_points_whose_source_fails_without_reading_any()
    {
        await weather.ForecastAsync(0, 0, Zurich, Ct);
        await weather.ForecastAsync(46.5218, 6.6327, Zurich, Ct);
        var reads = source.Reads;

        var failing = weather.Failing(["0.00_0.00", "46.52_6.63", "47.37_8.54"]);

        Assert.Equal(["0.00_0.00"], failing.Keys);
        Assert.Equal(clock.GetUtcNow(), failing["0.00_0.00"]);
        Assert.Equal(reads, source.Reads);
    }

    [Fact]
    public void The_days_are_cut_at_the_company_midnight_with_the_sky_of_the_early_afternoon()
    {
        var now = new DateTimeOffset(2026, 12, 11, 22, 30, 0, TimeSpan.Zero);
        var hours = Enumerable.Range(0, 48)
            .Select(h => new WeatherHour(now.AddHours(h - 1), h, h is 14 or 15 ? Sky.Snow : Sky.Cloudy, false, 10, 0, 70))
            .ToList();

        var days = WeatherDays.Of(hours, Zurich, now);

        Assert.Equal((new DateOnly(2026, 12, 11), 0.0, 1.0), (days[0].Date, days[0].Min, days[0].Max));
        Assert.Equal((new DateOnly(2026, 12, 12), 2.0, 25.0, Sky.Snow), (days[1].Date, days[1].Min, days[1].Max, days[1].Sky));
    }

    [Fact]
    public void An_answer_of_MET_Norway_reads_into_hours_with_their_sky_and_the_wind_in_km_h()
    {
        const string json = """
            {"properties":{"timeseries":[
              {"time":"2026-12-11T10:00:00Z","data":{"instant":{"details":{"air_temperature":8.44,"wind_speed":4.0,"relative_humidity":81}},
               "next_1_hours":{"summary":{"symbol_code":"lightrainshowers_day"},"details":{"precipitation_amount":0.4}}}},
              {"time":"2026-12-11T09:00:00Z","data":{"instant":{"details":{"air_temperature":7.0,"wind_speed":2.5}},
               "next_6_hours":{"summary":{"symbol_code":"partlycloudy_night"}}}},
              {"time":"2026-12-11T11:00:00Z","data":{"instant":{"details":{"wind_speed":2.5}}}}
            ]}}
            """;

        var hours = MetNorwayParser.Parse(Encoding.UTF8.GetBytes(json))!;

        Assert.Equal(2, hours.Count);
        Assert.Equal((Sky.Partly, true, 9.0), (hours[0].Sky, hours[0].Night, hours[0].Wind));
        Assert.Equal((Sky.Rain, false, 8.4, 14.0, 0.4), (hours[1].Sky, hours[1].Night, hours[1].Temperature, hours[1].Wind, hours[1].Rain));
        Assert.Null(MetNorwayParser.Parse("pas du json"u8));
        Assert.Null(MetNorwayParser.Parse("""{"properties":{"timeseries":[]}}"""u8));
    }

    [Theory]
    [InlineData("clearsky_day", Sky.Clear, false)]
    [InlineData("fair_night", Sky.Clear, true)]
    [InlineData("partlycloudy_polartwilight", Sky.Partly, true)]
    [InlineData("cloudy", Sky.Cloudy, false)]
    [InlineData("fog", Sky.Fog, false)]
    [InlineData("heavyrain", Sky.Rain, false)]
    [InlineData("lightsleetshowers_day", Sky.Sleet, false)]
    [InlineData("snow", Sky.Snow, false)]
    [InlineData("rainandthunder", Sky.Storm, false)]
    public void Each_symbol_of_MET_Norway_has_its_sky(string symbol, string sky, bool night) =>
        Assert.Equal((sky, night), SkyOf.Symbol(symbol));

    private sealed class Clock : TimeProvider
    {
        private DateTimeOffset now = new(2026, 12, 11, 9, 20, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => now;

        public void Pass(TimeSpan time) => now += time;
    }
}
