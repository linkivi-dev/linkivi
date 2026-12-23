using Linkivi.Integrations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Integrations.Payments;

internal sealed class PaymentWatch(IPaymentKeys keys, IStripeAccount stripe, IntegrationsDbContext db, TimeProvider clock) : IPaymentWatch
{
    /// <summary>Stripe tries a notice again for three days.</summary>
    private static readonly TimeSpan Span = TimeSpan.FromDays(3);

    /// <summary>A notice this fresh may simply be on its way.</summary>
    private static readonly TimeSpan OnItsWay = TimeSpan.FromMinutes(15);

    public async Task<PaymentNotices?> ReadAsync(CancellationToken cancellationToken = default)
    {
        if (await keys.GetAsync(cancellationToken).ConfigureAwait(false) is not { } plugged)
        {
            return null;
        }

        var now = clock.GetUtcNow();
        var last = await db.Providers.Where(p => p.Key == PaymentKeysReader.Key).Select(p => p.LastNoticeAt)
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return new PaymentNotices(last, await stripe.UndeliveredAsync(plugged.SecretKey, now - Span, now - OnItsWay, cancellationToken).ConfigureAwait(false));
    }
}
