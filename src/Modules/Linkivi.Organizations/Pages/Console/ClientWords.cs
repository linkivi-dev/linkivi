using System.Globalization;
using Linkivi.Organizations.Console;
using Linkivi.Organizations.Contracts;
using Linkivi.Ui;
using Microsoft.Extensions.Localization;

namespace Linkivi.Organizations.Pages.Console;

/// <summary>How the console words a client: its state, the note under its offer, its filters (administration.md, rules 1 and 2).</summary>
internal static class ClientWords
{
    public const string StateKey = "state";
    public const string PlanKey = "plan";
    public const string OfflineKey = "offline";

    public static readonly IReadOnlyList<string> Keys = [FilterQuery.SearchKey, StateKey, PlanKey, OfflineKey];

    public static string Tag(ClientState state) => state switch
    {
        ClientState.Active => "tag tag-ok",
        ClientState.Invited => "tag tag-sync",
        ClientState.FreeEnded or ClientState.PaymentEnded => "tag tag-warn",
        _ => "tag",
    };

    /// <summary>Under the pill of Free: the days left, or the day it ended.</summary>
    public static string? Note(ClientRow client, IStringLocalizer t, DateTimeOffset now) => client.Offer switch
    {
        { Suspension: Suspension.FreeEnded, FreeEndsAt: { } ended } => t["EndedOn", Day(ended, client.TimeZone)].Value,
        _ when client.Offer.DaysLeft(now) is { } days => t["DaysLeft", days].Value,
        _ => null,
    };

    /// <summary>A day as the client lives it, in its time zone.</summary>
    public static string Day(DateTimeOffset at, string timeZone) => Local(at, timeZone).ToString("d MMM yyyy", CultureInfo.CurrentCulture);

    public static string LongDay(DateTimeOffset? at, string timeZone) => at is { } day ? Local(day, timeZone).ToString("D", CultureInfo.CurrentCulture) : "";

    public static DateTimeOffset Local(DateTimeOffset at, string timeZone) =>
        TimeZoneInfo.ConvertTime(at, TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out var zone) ? zone : TimeZoneInfo.Utc);

    /// <summary>The device a player says it is (« web », « android »…), or its own word for one the console does not know.</summary>
    public static string Device(string? device, IStringLocalizer t) => device is null ? t["DeviceUnknown"]
        : t["Device_" + device] is { ResourceNotFound: false } known ? known.Value : device;

    /// <summary>Why an invitation could not be sent again.</summary>
    public static string ResendFailure(ClientChange change, IStringLocalizer t) => t[change switch
    {
        ClientChange.TooManyEmails => "TooManyEmails",
        ClientChange.HasAccount => "ResendHasAccount",
        _ => "NotAllowed",
    }];

    public static IReadOnlyList<ClientRow> Filter(IReadOnlyList<ClientRow> clients, FilterQuery query)
    {
        IEnumerable<ClientRow> kept = clients;
        if (query.Search is { } search)
        {
            kept = kept.Where(c => c.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                || (c.OwnerEmail?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        if (Enum.TryParse<ClientState>(query[StateKey], out var state))
        {
            kept = kept.Where(c => c.State == state);
        }

        if (Enum.TryParse<Plan>(query[PlanKey], out var plan))
        {
            kept = kept.Where(c => c.Offer.Plan == plan);
        }

        if (query.Is(OfflineKey, "1"))
        {
            kept = kept.Where(c => c.Offline > 0 && !c.Offer.Suspended);
        }

        return [.. kept];
    }

    public static IReadOnlyList<FilterGroup> Groups(FilterQuery query, IStringLocalizer t, IStringLocalizer offers) =>
    [
        new(t["State"], [.. Enum.GetValues<ClientState>().Select(s => query.Option(StateKey, s.ToString(), t["State_" + s]))]),
        new(t["Plan"], [.. Enum.GetValues<Plan>().Select(p => query.Option(PlanKey, p.ToString(), offers["Plan_" + p]))]),
        new(t["Screens"], [query.Option(OfflineKey, "1", t["WithOffline"])]),
    ];
}
