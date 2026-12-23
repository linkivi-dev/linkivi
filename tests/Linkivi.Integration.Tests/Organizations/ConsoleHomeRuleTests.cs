using Linkivi.Organizations.Billing;
using Linkivi.Organizations.Console;
using Linkivi.Organizations.Contracts;

namespace Linkivi.Integration.Tests.Organizations;

/// <summary>What « Accueil » of the console calls to do, and the revenue (administration.md, rules 40 and 41).</summary>
public class ConsoleHomeRuleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(2, true)]
    [InlineData(2.1, false)]
    public void A_trial_is_to_do_in_its_last_two_days(double days, bool expected)
    {
        var todos = Todos(Client(freeEndsIn: days));

        Assert.Equal(expected, todos is [{ Kind: TodoKind.Trial }]);
    }

    [Fact]
    public void An_invitation_is_to_do_after_three_days_and_takes_the_place_of_the_end_of_the_trial()
    {
        var client = Client(freeEndsIn: 1, state: ClientState.Invited);

        var late = HomeTodos.Of([client], NoSubscription, new Dictionary<Guid, DateTimeOffset> { [client.Id] = Now.AddDays(-3) }, Now);
        var fresh = HomeTodos.Of([client], NoSubscription, new Dictionary<Guid, DateTimeOffset> { [client.Id] = Now.AddDays(-2) }, Now);

        Assert.Equal(TodoKind.Invitation, Assert.Single(late).Kind);
        Assert.Equal(TodoKind.Trial, Assert.Single(fresh).Kind);
    }

    [Theory]
    [InlineData(Suspension.FreeEnded, 23, true)]
    [InlineData(Suspension.PaymentEnded, 23, true)]
    [InlineData(Suspension.FreeEnded, 22, false)]
    [InlineData(Suspension.Team, 200, false)]
    public void An_erasure_is_to_do_seven_days_before_and_never_after_a_suspension_by_the_team(Suspension suspension, int suspendedFor, bool expected)
    {
        var client = Client() with { Offer = new OfferStatus(Plan.Free, Now.AddDays(-suspendedFor), suspension, Now.AddDays(-suspendedFor)) };

        Assert.Equal(expected, Todos(client) is [{ Kind: TodoKind.Erasure }]);
    }

    [Fact]
    public void A_refused_card_comes_first_and_a_cancellation_counts_in_its_last_thirty_days()
    {
        var (refused, leaving, later, trial) = (Client(Plan.Pro), Client(Plan.Pro), Client(Plan.Pro), Client(freeEndsIn: 1));
        var subscriptions = new Dictionary<Guid, Subscription>
        {
            [leaving.Id] = Paid(cancelsAt: Now.AddDays(30)),
            [later.Id] = Paid(cancelsAt: Now.AddDays(31)),
            [refused.Id] = Paid(SubscriptionState.PastDue, failedAt: Now.AddDays(-4)),
        };

        var todos = HomeTodos.Of([trial, leaving, later, refused], subscriptions, NoInvitation, Now);

        Assert.Equal([(TodoKind.Payment, refused.Id), (TodoKind.Trial, trial.Id), (TodoKind.Cancellation, leaving.Id)], todos.Select(t => (t.Kind, t.Client.Id)));
        Assert.Equal(Now.AddDays(10), todos[0].At);
    }

    [Fact]
    public void The_revenue_is_a_month_of_what_is_paid_storage_included_and_a_year_counts_for_a_twelfth()
    {
        var monthly = Paid(screens: 3);
        monthly.StoragePrice = 10;
        var yearly = Paid(screens: 2);
        yearly.Period = BillingPeriod.Yearly;
        var trial = Paid(screens: 50);
        trial.Trialing = true;

        var revenue = HomeTodos.Revenue([monthly, yearly, trial, Paid(SubscriptionState.Ended)], annualFreeMonths: 3, live: true);

        // 3 screens at 20 and 10 of storage, then 2 screens at 20 for 9 months out of 12.
        Assert.Equal(new HomeRevenue(70 + 30, 2, true), revenue);
    }

    private static readonly Dictionary<Guid, Subscription> NoSubscription = [];
    private static readonly Dictionary<Guid, DateTimeOffset> NoInvitation = [];

    private static IReadOnlyList<HomeTodo> Todos(ClientRow client) => HomeTodos.Of([client], NoSubscription, NoInvitation, Now);

    private static ClientRow Client(Plan plan = Plan.Free, double? freeEndsIn = null, ClientState state = ClientState.Active) => new(
        Guid.CreateVersion7(), "Horizon SA", "Claire", "claire@horizon-sa.test",
        new OfferStatus(plan, freeEndsIn is { } days ? Now.AddDays(days) : null, Suspension.None, null), 1, 0, Now.AddDays(-5), state, "Europe/Zurich");

    private static Subscription Paid(
        SubscriptionState state = SubscriptionState.Active, int screens = 1, DateTimeOffset? failedAt = null, DateTimeOffset? cancelsAt = null) => new()
        {
            CustomerId = "cus_test",
            ProviderId = "sub_test",
            Plan = Plan.Pro,
            MonthlyPrice = 20,
            Screens = screens,
            State = state,
            PaymentFailedAt = failedAt,
            CancelsAt = cancelsAt,
        };
}
