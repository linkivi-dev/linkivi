using Linkivi.Accounts.Contracts;
using Linkivi.Immich.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Immich;

/// <summary>The address and the key of the organization's server, and what an answer means for it: a refused key puts it « À reconnecter ».</summary>
internal sealed class ImmichKey(ImmichDbContext db, ISignedInPerson person, IDataProtectionProvider protection, TimeProvider clock)
{
    private readonly IDataProtector keys = protection.CreateProtector(ImmichAccountService.KeyPurpose);

    /// <summary>Null without a server; <see cref="ImmichReach.Lost"/> while it is « À reconnecter ».</summary>
    public async Task<(Uri Address, string Key, ImmichReach Reach)?> ReadAsync(CancellationToken cancellationToken)
    {
        if (person.Organization is null || await db.Accounts.AsNoTracking().SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) is not { } account)
        {
            return null;
        }

        if (account.LostAt is not null || ImmichAddress.Check(account.Address) is not { } address)
        {
            return (new Uri("https://immich.invalid"), "", ImmichReach.Lost);
        }

        try
        {
            return (address, keys.Unprotect(account.ApiKey), ImmichReach.Ready);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return (address, "", ImmichReach.Lost);
        }
    }

    /// <summary>The reach when the server is not ready: none, or « À reconnecter ».</summary>
    public async Task<ImmichReach> ReachAsync(CancellationToken cancellationToken) =>
        await ReadAsync(cancellationToken).ConfigureAwait(false) is { } found ? found.Reach : ImmichReach.NoServer;

    /// <summary>What a hearing means for the page; a refused key marks the server « À reconnecter ».</summary>
    public async Task<ImmichReach> HeardAsync(Hearing hearing, CancellationToken cancellationToken)
    {
        if (hearing == Hearing.Refused)
        {
            if (await db.Accounts.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) is { LostAt: null } account)
            {
                account.LostAt = clock.GetUtcNow();
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            return ImmichReach.Lost;
        }

        return hearing == Hearing.Down ? ImmichReach.Down : ImmichReach.Ready;
    }
}
