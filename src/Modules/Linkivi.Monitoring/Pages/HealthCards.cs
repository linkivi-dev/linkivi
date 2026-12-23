using Linkivi.Monitoring.Health;

namespace Linkivi.Monitoring.Pages;

/// <summary>The cards of the page; each opens its details in a window (administration.md, rule 28).</summary>
public enum HealthCard
{
    Server,
    Backup,
    Videos,
    Screens,
    Outside,
    Errors,
}

internal static class HealthCards
{
    /// <summary>The card that holds the details of this light.</summary>
    public static HealthCard Of(HealthKey key) => key switch
    {
        HealthKey.Conversion or HealthKey.WorkFiles => HealthCard.Videos,
        HealthKey.Screens => HealthCard.Screens,
        HealthKey.Backup or HealthKey.PcCopy => HealthCard.Backup,
        HealthKey.Emails or HealthKey.Payments => HealthCard.Outside,
        _ when HealthRules.IsOutside(key) => HealthCard.Outside,
        _ => HealthCard.Server,
    };

    /// <summary>The worst light of the card; an error has none.</summary>
    public static HealthLevel Level(HealthCard card, HealthSnapshot now) => card == HealthCard.Errors ? HealthLevel.Unknown
        : Enum.GetValues<HealthKey>().Where(k => Of(k) == card).Max(k => HealthRules.Level(k, now));

    /// <summary>The outside services Linkivi uses: always the e-mails, then those that are plugged or were called since it started.</summary>
    public static IReadOnlyList<HealthKey> Used(HealthSnapshot now) =>
    [
        .. Enum.GetValues<HealthKey>().Where(k => Of(k) == HealthCard.Outside).Where(k => k switch
        {
            HealthKey.Emails => true,
            HealthKey.Payments => now.Application.Payments is not null,
            HealthKey.ObjectStorage => now.Application.StorePlugged,
            _ => HealthRules.CallsOf(k, now) is not null,
        }),
    ];

    public static IReadOnlyList<HealthKey> Unused(HealthSnapshot now) =>
        [.. Enum.GetValues<HealthKey>().Where(k => Of(k) == HealthCard.Outside).Except(Used(now))];

    public static string Link(HealthCard card) => HealthPage.Link("open=" + card.ToString().ToLowerInvariant());
}
