namespace Linkivi.Organizations.Billing;

/// <summary>The limits of an offer as the team sets them (facturation.md, rule 19), in the units of Console › Offres.</summary>
public sealed record PlanLimits(int VideoMegabytes, int VideoMinutes, int StorageGigabytes)
{
    /// <summary>2 GB and 2 hours: what the import takes whatever the offer (medias.md, rule 11).</summary>
    public const int VideoMegabytesMax = 2048;

    public const int VideoMinutesMax = 120;

    public const int StorageGigabytesMax = 100_000;

    public long VideoBytes => VideoMegabytes * 1024L * 1024;

    public int VideoSeconds => VideoMinutes * 60;

    public bool Valid =>
        VideoMegabytes is > 0 and <= VideoMegabytesMax && VideoMinutes is > 0 and <= VideoMinutesMax && StorageGigabytes is > 0 and <= StorageGigabytesMax;

    public static long Bytes(int gigabytes) => gigabytes * 1024L * 1024 * 1024;
}

/// <summary>What Console › Offres sets (administration.md, rule 18).</summary>
public sealed record OfferTerms(
    decimal EssentialPrice, decimal ProPrice, int AnnualFreeMonths, PlanLimits Trial, PlanLimits Essential, PlanLimits Pro,
    int StorageStepGigabytes, decimal StorageStepPrice);
