using Linkivi.Organizations.Billing;
using Linkivi.Organizations.Contracts;

namespace Linkivi.Organizations.Console;

/// <summary>Why a client needs the Linkivi team, in the order of « À faire » (administration.md, rule 40).</summary>
public enum TodoKind
{
    /// <summary>A card was refused; <see cref="HomeTodo.At"/> is the day of the suspension.</summary>
    Payment,

    Trial,

    /// <summary>The owner has not answered; <see cref="HomeTodo.At"/> is the day it was sent.</summary>
    Invitation,

    Cancellation,

    /// <summary>The data of a suspended client is about to be erased.</summary>
    Erasure,
}

/// <summary>A line of « À faire » about a client.</summary>
public sealed record HomeTodo(TodoKind Kind, ClientRow Client, DateTimeOffset At);

/// <summary>What the subscriptions paid by card bring in a month, excluding VAT (rule 41); <paramref name="Live"/> is null while Stripe is not plugged.</summary>
public sealed record HomeRevenue(decimal Monthly, int Clients, bool? Live);

/// <summary>What the home page of the console decides from the clients, their subscriptions and their invitations.</summary>
internal static class HomeTodos
{
    public const int TrialDays = 2;
    public const int InvitationDays = 3;
    public const int CancellationDays = 30;
    public const int ErasureDays = 7;

    /// <param name="clients">Every client.</param>
    /// <param name="subscriptions">The subscriptions that still run, by client.</param>
    /// <param name="invited">The day of the last invitation sent to an owner who has not answered, by client.</param>
    /// <param name="now">The moment the page is read.</param>
    public static IReadOnlyList<HomeTodo> Of(
        IReadOnlyList<ClientRow> clients, IReadOnlyDictionary<Guid, Subscription> subscriptions, IReadOnlyDictionary<Guid, DateTimeOffset> invited, DateTimeOffset now) =>
        [.. clients.SelectMany(c => Of(c, subscriptions.GetValueOrDefault(c.Id), invited, now)).OrderBy(t => t.Kind).ThenBy(t => t.At).ThenBy(t => t.Client.Name, StringComparer.CurrentCulture)];

    public static bool EndsSoon(ClientRow client, DateTimeOffset now) => client.Offer.DaysLeft(now) <= TrialDays;

    /// <summary>A year counts for a twelfth of each month; nothing is counted before the first payment.</summary>
    public static HomeRevenue Revenue(IReadOnlyCollection<Subscription> subscriptions, int annualFreeMonths, bool? live)
    {
        var paying = subscriptions.Where(s => s.State != SubscriptionState.Ended && !s.Trialing).ToList();
        return new HomeRevenue(paying.Sum(s => s.Paid.Amount(s.Period, annualFreeMonths) / (s.Period == BillingPeriod.Yearly ? 12 : 1)), paying.Count, live);
    }

    private static IEnumerable<HomeTodo> Of(ClientRow client, Subscription? subscription, IReadOnlyDictionary<Guid, DateTimeOffset> invited, DateTimeOffset now)
    {
        if (client.Offer.Suspended)
        {
            if (client.Offer.ErasedAt is { } erased && erased <= now.AddDays(ErasureDays))
            {
                yield return new HomeTodo(TodoKind.Erasure, client, erased);
            }

            yield break;
        }

        if (subscription is { State: SubscriptionState.PastDue, PaymentFailedAt: { } failed })
        {
            yield return new HomeTodo(TodoKind.Payment, client, failed.AddDays(OfferStatus.PaymentGraceDays));
        }
        else if (subscription is { State: SubscriptionState.Active, CancelsAt: { } end } && end <= now.AddDays(CancellationDays))
        {
            yield return new HomeTodo(TodoKind.Cancellation, client, end);
        }

        if (client.State == ClientState.Invited && invited.TryGetValue(client.Id, out var sent) && sent <= now.AddDays(-InvitationDays))
        {
            yield return new HomeTodo(TodoKind.Invitation, client, sent);
        }
        else if (subscription is null && EndsSoon(client, now))
        {
            yield return new HomeTodo(TodoKind.Trial, client, client.Offer.FreeEndsAt!.Value);
        }
    }
}
