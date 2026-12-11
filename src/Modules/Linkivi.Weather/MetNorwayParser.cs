using System.Text.Json;
using Linkivi.Weather.Contracts;

namespace Linkivi.Weather;

/// <summary>
/// Reads MET Norway's « locationforecast 2.0 compact » (ADR 0030): one hour per entry of « timeseries », the sky from the symbol of the next
/// hour, or of the next 6 hours further on, the wind turned from m/s into km/h.
/// </summary>
internal static class MetNorwayParser
{
    public static IReadOnlyList<WeatherHour>? Parse(ReadOnlySpan<byte> json)
    {
        try
        {
            var reader = new Utf8JsonReader(json);
            using var document = JsonDocument.ParseValue(ref reader);
            if (!document.RootElement.TryGetProperty("properties", out var properties) || !properties.TryGetProperty("timeseries", out var series)
                || series.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var hours = new List<WeatherHour>();
            foreach (var entry in series.EnumerateArray())
            {
                if (Hour(entry) is { } hour)
                {
                    hours.Add(hour);
                }
            }

            return hours.Count == 0 ? null : hours.OrderBy(h => h.At).ToList();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static WeatherHour? Hour(JsonElement entry)
    {
        if (!entry.TryGetProperty("time", out var time) || !time.TryGetDateTimeOffset(out var at) || !entry.TryGetProperty("data", out var data)
            || !data.TryGetProperty("instant", out var instant) || !instant.TryGetProperty("details", out var details)
            || Number(details, "air_temperature") is not { } temperature)
        {
            return null;
        }

        var next = Next(data, "next_1_hours") ?? Next(data, "next_6_hours") ?? Next(data, "next_12_hours");
        if (next?.Symbol is not { } symbol)
        {
            return null;
        }

        var (sky, night) = SkyOf.Symbol(symbol);
        return new WeatherHour(at.ToUniversalTime(), Math.Round(temperature, 1), sky, night,
            Math.Round((Number(details, "wind_speed") ?? 0) * 3.6), next.Value.Rain ?? 0, Math.Round(Number(details, "relative_humidity") ?? 0));
    }

    private static (string? Symbol, double? Rain)? Next(JsonElement data, string name)
    {
        if (!data.TryGetProperty(name, out var next))
        {
            return null;
        }

        var symbol = next.TryGetProperty("summary", out var summary) && summary.TryGetProperty("symbol_code", out var code) ? code.GetString() : null;
        var rain = next.TryGetProperty("details", out var details) ? Number(details, "precipitation_amount") : null;
        return symbol is null ? null : (symbol, rain);
    }

    private static double? Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;
}

/// <summary>The sky of a MET Norway symbol (« lightrainshowers_day » → rain, day), the same 8 for every source (applications.md, rule 67).</summary>
internal static class SkyOf
{
    public static (string Sky, bool Night) Symbol(string symbol)
    {
        var parts = symbol.Split('_');
        var name = parts[0];
        var night = parts.Length > 1 && parts[1] is "night" or "polartwilight";
        var sky = name.Contains("thunder", StringComparison.Ordinal) ? Sky.Storm
            : name.Contains("sleet", StringComparison.Ordinal) ? Sky.Sleet
            : name.Contains("snow", StringComparison.Ordinal) ? Sky.Snow
            : name.Contains("rain", StringComparison.Ordinal) ? Sky.Rain
            : name == "fog" ? Sky.Fog
            : name == "cloudy" ? Sky.Cloudy
            : name == "partlycloudy" ? Sky.Partly
            : Sky.Clear;
        return (sky, night);
    }
}
