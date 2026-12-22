using System.Security.Cryptography;
using Linkivi.Accounts.Contracts;
using Linkivi.Integrations.Checks;
using Linkivi.Integrations.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Integrations.Console;

/// <summary>
/// Console › Intégrations (administration.md, rules 10 to 16), for the Linkivi team only, whatever the page did. A change applies at
/// once, without restart: <see cref="IntegrationReader"/> reads the database at each request.
/// </summary>
internal sealed class ProviderSettings(
    IntegrationsDbContext db, ServerSettings server, ICredentialsCheck check, IApplicationCensus census, ISignedInPerson person,
    IDataProtectionProvider protection, TimeProvider clock)
{
    private static readonly TimeSpan PendingLife = TimeSpan.FromMinutes(30);

    private readonly IDataProtector secrets = protection.CreateProtector(IntegrationReader.Purpose);
    private readonly ITimeLimitedDataProtector pending = protection.CreateProtector("Linkivi.Integrations.Pending").ToTimeLimitedDataProtector();

    private string Team => person.Account is { IsSuperAdmin: true } account ? account.Email : throw new UnauthorizedAccessException();

    public async Task<IReadOnlyList<ProviderLine>> ListAsync(CancellationToken cancellationToken = default)
    {
        _ = Team;
        var rows = await db.Providers.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var lines = new List<ProviderLine>();
        foreach (var provider in ProviderCatalog.All)
        {
            lines.Add(await LineAsync(provider, rows.FirstOrDefault(r => r.Key == provider.Key), cancellationToken).ConfigureAwait(false));
        }

        return lines;
    }

    public async Task<ProviderDetails?> DetailsAsync(string key, CancellationToken cancellationToken = default)
    {
        _ = Team;
        if (ProviderCatalog.Find(key) is not { } provider)
        {
            return null;
        }

        var row = await db.Providers.AsNoTracking().SingleOrDefaultAsync(p => p.Key == key, cancellationToken).ConfigureAwait(false);
        var events = await db.Events.AsNoTracking().Where(e => e.ProviderKey == key).OrderByDescending(e => e.At).Take(10)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return new ProviderDetails(await LineAsync(provider, row, cancellationToken).ConfigureAwait(false), server.For(key)?.ClientId, events);
    }

    /// <summary>« Tester »: asks the provider, saves nothing, except the state of credentials already saved and tested as they are.</summary>
    public async Task<SaveResult> TestAsync(string key, ProviderInput input, string origin, CancellationToken cancellationToken = default)
    {
        _ = Team;
        var (provider, row) = await FindAsync(key, cancellationToken).ConfigureAwait(false);
        if (Resolve(provider, row, input) is not { } credentials)
        {
            return new SaveResult(SaveOutcome.Missing);
        }

        if (provider.IsApple && !AppleSecret.IsKey(credentials.ClientSecret))
        {
            return new SaveResult(SaveOutcome.KeyInvalid);
        }

        var result = await check.CheckAsync(provider, credentials, server.Callback(provider, origin), cancellationToken).ConfigureAwait(false);
        var asSaved = server.For(key) is null && row is { HasCredentials: true } && input.Secret is null && credentials.ClientId == row.ClientId;
        if (asSaved && result.Outcome != CheckOutcome.Unreachable)
        {
            row!.Refused = result.Outcome == CheckOutcome.Refused;
            row.CheckedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return new SaveResult(result.Outcome switch
        {
            CheckOutcome.Accepted => SaveOutcome.Saved,
            CheckOutcome.Refused => SaveOutcome.Refused,
            _ => SaveOutcome.Unreachable,
        }, result);
    }

    /// <summary>« Enregistrer » (rule 11): tests again and keeps only credentials the provider accepted; the switches alone when the server gives them.</summary>
    public async Task<SaveResult> SaveAsync(string key, ProviderInput input, string origin, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var team = Team;
        var (provider, row) = await FindAsync(key, cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        if (server.For(key) is not null)
        {
            row ??= db.Providers.Add(new PluggedProvider { Key = key }).Entity;
            Switch(provider, row, input, team, now);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return new SaveResult(SaveOutcome.Saved);
        }

        var test = await TestAsync(key, input, origin, cancellationToken).ConfigureAwait(false);
        if (test.Outcome != SaveOutcome.Saved)
        {
            return test;
        }

        var first = row is not { HasCredentials: true };
        row ??= db.Providers.Add(new PluggedProvider { Key = key }).Entity;
        var clientId = input.ClientId!.Trim();
        if (!first && row.ClientId != clientId)
        {
            Journal(key, ProviderAction.ClientIdChanged, team, now);
        }

        row.ClientId = clientId;
        if (input.Secret is { Length: > 0 } secret)
        {
            row.Secret = secrets.Protect(secret);
            row.SecretSavedAt = now;
            if (!first)
            {
                Journal(key, ProviderAction.SecretReplaced, team, now);
            }
        }

        if (provider.IsApple)
        {
            (row.TeamId, row.KeyId) = (input.TeamId?.Trim(), input.KeyId?.Trim());
        }

        if (first)
        {
            row.PluggedAt = now;
            Journal(key, ProviderAction.Plugged, team, now);
        }

        Switch(provider, row, input, team, now);
        (row.Refused, row.CheckedAt) = (false, now);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new SaveResult(first ? SaveOutcome.Plugged : SaveOutcome.Saved, test.Check);
    }

    /// <summary>« Débrancher » (rule 14): the credentials and switches leave Linkivi; nothing changes at the companies.</summary>
    public async Task<bool> UnplugAsync(string key, CancellationToken cancellationToken = default)
    {
        var team = Team;
        if (server.For(key) is not null || await db.Providers.SingleOrDefaultAsync(p => p.Key == key, cancellationToken).ConfigureAwait(false) is not { HasCredentials: true } row)
        {
            return false;
        }

        db.Providers.Remove(row);
        Journal(key, ProviderAction.Unplugged, team, clock.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>The return address to declare in the provider's portal (rule 11).</summary>
    public string Callback(ShippedProvider provider, string origin) => server.Callback(provider, origin);

    /// <summary>The return address of the applications, when it is another one (Google); null otherwise.</summary>
    public string? AppsCallback(ShippedProvider provider, string origin) => server.AppsCallback(provider, origin);

    /// <summary>A secret typed then tested, kept in the page for « Enregistrer » without showing it again.</summary>
    public string Seal(string secret) => pending.Protect(secret, PendingLife);

    public string? Unseal(string? sealedSecret)
    {
        if (string.IsNullOrEmpty(sealedSecret))
        {
            return null;
        }

        try
        {
            return pending.Unprotect(sealedSecret);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    /// <summary>The saved secret, or none when it can no longer be read (Data Protection keys lost): it has to be typed again.</summary>
    private string? Saved(PluggedProvider row)
    {
        try
        {
            return secrets.Unprotect(row.Secret!);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private async Task<ProviderLine> LineAsync(ShippedProvider provider, PluggedProvider? row, CancellationToken cancellationToken)
    {
        var state = server.For(provider.Key) is not null ? ProviderState.Server
            : row is { HasCredentials: true } ? row.Refused ? ProviderState.Refused : ProviderState.Plugged
            : ProviderState.NotPlugged;
        var companies = provider.Applications.Count > 0 ? await census.CompaniesWithAsync(provider.Applications, cancellationToken).ConfigureAwait(false) : 0;
        return new ProviderLine(provider, state, row, companies);
    }

    private async Task<(ShippedProvider, PluggedProvider?)> FindAsync(string key, CancellationToken cancellationToken) =>
        (ProviderCatalog.Find(key) ?? throw new ArgumentException($"Unknown provider {key}.", nameof(key)),
         await db.Providers.SingleOrDefaultAsync(p => p.Key == key, cancellationToken).ConfigureAwait(false));

    private ProviderCredentials? Resolve(ShippedProvider provider, PluggedProvider? row, ProviderInput input)
    {
        if (server.For(provider.Key) is { } configured)
        {
            return configured;
        }

        var secret = input.Secret is { Length: > 0 } typed ? typed : row is { HasCredentials: true } ? Saved(row) : null;
        if (string.IsNullOrWhiteSpace(input.ClientId) || secret is null
            || (provider.IsApple && (string.IsNullOrWhiteSpace(input.TeamId) || string.IsNullOrWhiteSpace(input.KeyId))))
        {
            return null;
        }

        return new ProviderCredentials(input.ClientId.Trim(), secret, input.TeamId?.Trim(), input.KeyId?.Trim());
    }

    private void Switch(ShippedProvider provider, PluggedProvider row, ProviderInput input, string team, DateTimeOffset now)
    {
        if (provider.SignIn && row.SignInOn != input.SignIn)
        {
            row.SignInOn = input.SignIn;
            Journal(provider.Key, input.SignIn ? ProviderAction.SignInOn : ProviderAction.SignInOff, team, now);
        }

        if (provider.Apps && row.AppsOn != input.Apps)
        {
            row.AppsOn = input.Apps;
            Journal(provider.Key, input.Apps ? ProviderAction.AppsOn : ProviderAction.AppsOff, team, now);
        }
    }

    private void Journal(string key, ProviderAction action, string team, DateTimeOffset now) =>
        db.Events.Add(new ProviderEvent { Id = Guid.CreateVersion7(), ProviderKey = key, Action = action, By = team, At = now });
}
