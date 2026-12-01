using System.Globalization;
using Microsoft.Extensions.Localization;

namespace Linkivi.Media.Pages;

/// <summary>« 412 Ko », « 2,4 Mo », « 1,2 Go » in French, « 412 KB », « 2.4 MB », « 1.2 GB » in English; « 2:15 » for a duration.</summary>
internal static class Sizes
{
    public static string Format(long bytes, IStringLocalizer<MediaText> text)
    {
        const double Kilo = 1024;
        if (bytes < Kilo * Kilo)
        {
            return text["SizeKb", Math.Max(1, (long)Math.Round(bytes / Kilo))];
        }

        var megabytes = bytes / (Kilo * Kilo);
        if (megabytes >= Kilo)
        {
            return text["SizeGb", (megabytes / Kilo).ToString("0.#", CultureInfo.CurrentCulture)];
        }

        return text["SizeMb", megabytes.ToString(megabytes < 10 ? "0.#" : "0", CultureInfo.CurrentCulture)];
    }

    /// <summary>« 0:42 », « 2:15 », « 1:05:30 »: the length of a video, rounded up to the second.</summary>
    public static string Clock(double seconds)
    {
        var whole = (int)Math.Ceiling(seconds);
        return whole >= 3600
            ? $"{whole / 3600}:{whole / 60 % 60:00}:{whole % 60:00}"
            : $"{whole / 60}:{whole % 60:00}";
    }
}
