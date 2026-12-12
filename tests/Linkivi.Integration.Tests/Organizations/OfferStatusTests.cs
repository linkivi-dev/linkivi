using Linkivi.Organizations.Contracts;

namespace Linkivi.Integration.Tests.Organizations;

/// <summary>The days left of Free and the day of the erasure (facturation.md, rules 2 and 4).</summary>
public class OfferStatusTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(7.0, 7)]
    [InlineData(6.5, 7)]
    [InlineData(0.5, 1)]
    [InlineData(-1.0, 0)]
    public void Free_counts_its_days_left_rounded_up(double days, int left) =>
        Assert.Equal(left, new OfferStatus(Plan.Free, Now.AddDays(days), Suspension.None, null).DaysLeft(Now));

    [Fact]
    public void A_paid_or_suspended_offer_has_no_days_left_and_only_the_end_of_Free_erases()
    {
        var team = new OfferStatus(Plan.Pro, null, Suspension.Team, Now);
        var ended = new OfferStatus(Plan.Free, Now, Suspension.FreeEnded, Now);

        Assert.Null(new OfferStatus(Plan.Pro, null, Suspension.None, null).DaysLeft(Now));
        Assert.Null(ended.DaysLeft(Now));
        Assert.Null(team.ErasedAt);
        Assert.Equal(Now.AddDays(30), ended.ErasedAt);
    }
}
