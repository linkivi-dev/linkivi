using Linkivi.Accounts.Contracts;
using Linkivi.Immich.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Immich;

/// <summary>
/// The Immich server of the organization (connexions.md, rules 11 to 15; ADR 0039): every member sees it, the owner and the administrators
/// test, connect and disconnect it.
/// </summary>
internal sealed class ImmichAccountService(
    ImmichDbContext db, ISignedInPerson person, IAccountDirectory directory, IImmichServer server, IDataProtectionProvider protection, TimeProvider clock)
    : IImmichAccount
{
    /// <summary>The purpose that protects the API keys.</summary>
    public const string KeyPurpose = "Linkivi.Immich.ApiKey";

    private readonly IDataProtector keys = protection.CreateProtector(KeyPurpose);

    public async Task<ImmichAccountView?> GetAsync(CancellationToken cancellationToken = default)
    {
        if (person.Organization is null || await db.Accounts.AsNoTracking().SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) is not { } account)
        {
            return null;
        }

        var by = await directory.FindAsync([account.ConnectedBy], cancellationToken).ConfigureAwait(false);
        return new ImmichAccountView(account.Address, account.UserName, account.Version, account.KeyEnd, account.ConnectedAt,
            by.TryGetValue(account.ConnectedBy, out var member) ? member.DisplayName : "")
        {
            Lost = account.LostAt is not null,
        };
    }

    public Task<ImmichTest> TestAsync(string? address, string? key, CancellationToken cancellationToken = default)
    {
        DemandManage();
        return TryAsync(address, key, cancellationToken);
    }

    public async Task<ImmichTest> ConnectAsync(string? address, string? key, CancellationToken cancellationToken = default)
    {
        DemandManage();
        var test = await TryAsync(address, key, cancellationToken).ConfigureAwait(false);
        if (!test.Ok)
        {
            return test;
        }

        var account = await db.Accounts.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (account is null)
        {
            account = new ImmichAccount();
            db.Accounts.Add(account);
        }

        var clean = key!.Trim();
        account.Address = ImmichAddress.Show(ImmichAddress.Check(address)!);
        account.ApiKey = keys.Protect(clean);
        account.KeyEnd = clean[^Math.Min(4, clean.Length)..];
        account.UserName = Cut(test.UserName, ImmichAccount.NameMaxLength);
        account.Version = test.Version;
        account.ConnectedAt = clock.GetUtcNow();
        account.ConnectedBy = person.Account!.Id;
        account.LostAt = null;
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
        }

        return test;
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        DemandManage();
        if (await db.Accounts.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) is { } account)
        {
            db.Accounts.Remove(account);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<bool> AutoUpdateAsync(CancellationToken cancellationToken = default) =>
        person.Organization is not null
        && await db.Preferences.AsNoTracking().Select(p => (bool?)p.AutoUpdate).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) != false;

    public async Task SetAutoUpdateAsync(bool enabled, CancellationToken cancellationToken = default)
    {
        DemandManage();
        var preference = await db.Preferences.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (preference is null)
        {
            preference = new ImmichPreference();
            db.Preferences.Add(preference);
        }

        preference.AutoUpdate = enabled;
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
        }
    }

    /// <summary>The address, then the server: its version, the key, its rights, the account and its albums (rule 105).</summary>
    private async Task<ImmichTest> TryAsync(string? address, string? key, CancellationToken cancellationToken)
    {
        if (ImmichAddress.Check(address) is not { } uri)
        {
            return new ImmichTest(ImmichProblem.Address);
        }

        if (string.IsNullOrWhiteSpace(key) || key.Trim().Length > 200)
        {
            return new ImmichTest(ImmichProblem.KeyRefused);
        }

        return await server.ProbeAsync(uri, key.Trim(), cancellationToken).ConfigureAwait(false) switch
        {
            Probe.TooOld old => new ImmichTest(ImmichProblem.TooOld, Version: old.Version),
            Probe.KeyRefused => new ImmichTest(ImmichProblem.KeyRefused),
            Probe.Reached reached when Missing(reached.Rights) is { Count: > 0 } missing =>
                new ImmichTest(ImmichProblem.MissingRights, reached.UserName, reached.Version, reached.Albums) { Missing = missing },
            Probe.Reached reached => new ImmichTest(null, reached.UserName, reached.Version, reached.Albums),
            _ => new ImmichTest(ImmichProblem.Unreachable),
        };
    }

    private static List<string> Missing(IReadOnlyList<string> rights) =>
        rights.Contains("all") ? [] : IImmichAccount.Rights.Where(r => !rights.Contains(r)).ToList();

    private static string Cut(string text, int length) => text.Length > length ? text[..length] : text;

    private void DemandManage()
    {
        if (person.Organization?.CanManage != true || person.Account is null)
        {
            throw new UnauthorizedAccessException("Only the owner and the administrators connect or disconnect the Immich server.");
        }
    }
}
