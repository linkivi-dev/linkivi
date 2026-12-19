using System.Security.Cryptography;
using Linkivi.Integrations.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Integrations.Payments;

/// <summary>What the Organizations module reads (ADR 0038): the keys of the server's configuration when set, otherwise the console's.</summary>
internal sealed class PaymentKeysReader(IntegrationsDbContext db, ServerSettings server, IDataProtectionProvider protection, TimeProvider clock)
    : IPaymentKeys
{
    public const string Key = "stripe";

    private readonly IDataProtector secrets = protection.CreateProtector(IntegrationReader.Purpose);

    public async Task<PaymentKeys?> GetAsync(CancellationToken cancellationToken = default)
    {
        if (server.Stripe() is { } configured)
        {
            var live = StripeKey.IsLive(configured.SecretKey);
            return new PaymentKeys(configured.SecretKey, configured.SigningSecret, StripeKey.Account("server", live), live, null);
        }

        var row = await db.Providers.AsNoTracking().SingleOrDefaultAsync(p => p.Key == Key, cancellationToken).ConfigureAwait(false);
        if (row is not { HasCredentials: true, SigningSecret: { } signing })
        {
            return null;
        }

        try
        {
            return new PaymentKeys(secrets.Unprotect(row.Secret!), secrets.Unprotect(signing), StripeKey.Account(row.ClientId!, row.Live), row.Live, row.PortalId);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    public async Task NoticeReceivedAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        await db.Providers.Where(p => p.Key == Key).ExecuteUpdateAsync(set => set.SetProperty(p => p.LastNoticeAt, now), cancellationToken)
            .ConfigureAwait(false);
    }
}
