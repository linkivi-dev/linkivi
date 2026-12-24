using System.Globalization;
using Linkivi.Organizations.Billing;
using Linkivi.Organizations.Contracts;
using Microsoft.Extensions.Localization;

namespace Linkivi.Organizations.Pages.Offers;

/// <summary>Weights, lengths and storage as the pages of the offer say them: « 500 Mo », « 2 Go », « 17,2 Go ».</summary>
internal static class OfferWords
{
    private const double Giga = 1024d * 1024 * 1024;

    public static string Weight(int megabytes, IStringLocalizer<OfferText> t) => megabytes % 1024 == 0 ? t["Gb", megabytes / 1024] : t["Mb", megabytes];

    public static string Gb(int gigabytes, IStringLocalizer<OfferText> t) => t["Gb", gigabytes.ToString("N0", CultureInfo.CurrentCulture)];

    public static string Used(long bytes, IStringLocalizer<OfferText> t) => bytes < Giga
        ? t["Mb", Math.Ceiling(bytes / (1024d * 1024)).ToString("0", CultureInfo.CurrentCulture)]
        : t["Gb", (bytes / Giga).ToString("0.#", CultureInfo.CurrentCulture)];

    /// <summary>« 20 Go de médias », « Vidéos jusqu'à 500 Mo et 15 minutes », « Toutes les fonctions » (facturation.md, rule 6).</summary>
    public static IReadOnlyList<string> Points(Plan plan, PlanLimits limits, IStringLocalizer<OfferText> t) =>
        [t["PointStorage", Gb(limits.StorageGigabytes, t)], t["PointVideo", Weight(limits.VideoMegabytes, t), limits.VideoMinutes], t[plan.HasRemoteControl() ? "PointAll" : "PointAllButRemote"]];

    public static string Money(decimal amount) => amount.ToString("N2", CultureInfo.CurrentCulture);
}
