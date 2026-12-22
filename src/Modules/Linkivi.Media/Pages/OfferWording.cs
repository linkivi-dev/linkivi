using Linkivi.Media.Contracts;
using Linkivi.Organizations.Contracts;
using Microsoft.Extensions.Localization;

namespace Linkivi.Media.Pages;

/// <summary>The words of the limits of the offer (medias.md, rules 10 to 10 ter; maquette medias-limites-par-offre.html).</summary>
internal static class OfferWording
{
    /// <summary>« 500 Mo au plus par vidéo avec Essentiel. », « 5 minutes au plus par vidéo pendant l'essai. »</summary>
    public static string Why(ImportRefusal refusal, OfferLimits limits, IStringLocalizer<MediaText> t)
    {
        ArgumentNullException.ThrowIfNull(limits);
        var suffix = limits.Plan switch { Plan.Free => t["DuringTrial"].Value, Plan.Essential => t["WithEssential"].Value, _ => "" };
        return refusal switch
        {
            ImportRefusal.TooHeavyForOffer => t["AtMost", Sizes.Format(limits.VideoBytes ?? ImportLimits.MaxVideoBytes, t), suffix],
            ImportRefusal.TooLongForOffer => t["AtMost", Minutes(limits.VideoSeconds ?? ImportLimits.MaxVideoSeconds, t), suffix],
            _ => t["NoteFull"],
        };
    }

    /// <summary>« 15 minutes », « 2 heures ».</summary>
    public static string Minutes(int seconds, IStringLocalizer<MediaText> t) => seconds >= 7200 ? t["Hours", seconds / 3600] : t["Minutes", seconds / 60];

    /// <summary>The first offer above the present one that takes the video; null when none does.</summary>
    public static OfferLimits? Fits(IReadOnlyList<OfferLimits> offers, OfferLimits present, ImportedFile file)
    {
        ArgumentNullException.ThrowIfNull(offers);
        ArgumentNullException.ThrowIfNull(present);
        ArgumentNullException.ThrowIfNull(file);
        return offers.FirstOrDefault(o => o.Plan > present.Plan && Takes(o, present, file));
    }

    public static bool Takes(OfferLimits offer, OfferLimits present, ImportedFile file) => file.Refusal == ImportRefusal.TooHeavyForOffer
        ? offer.VideoBytes > present.VideoBytes && offer.VideoBytes >= file.Size
        : offer.VideoSeconds > present.VideoSeconds && offer.VideoSeconds >= Math.Floor(file.Seconds);

    /// <summary>« Choisir une offre » during the trial, « Passer à Pro », « Ajouter du stockage ».</summary>
    public static string Action(ImportRefusal refusal, Plan plan, IStringLocalizer<MediaText> t) =>
        plan == Plan.Free ? t["ChooseOffer"] : refusal == ImportRefusal.StorageFull ? t["AddStorage"] : t["MoveToPro"];
}
