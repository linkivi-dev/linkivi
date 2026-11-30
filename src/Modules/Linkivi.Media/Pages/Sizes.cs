using System.Globalization;
using Microsoft.Extensions.Localization;

namespace Linkivi.Media.Pages;

/// <summary>« 412 Ko », « 2,4 Mo » in French, « 412 KB », « 2.4 MB » in English.</summary>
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
        return text["SizeMb", megabytes.ToString(megabytes < 10 ? "0.#" : "0", CultureInfo.CurrentCulture)];
    }
}
