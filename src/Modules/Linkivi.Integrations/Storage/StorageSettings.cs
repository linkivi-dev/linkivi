using Linkivi.Accounts.Contracts;
using Linkivi.Integrations.Console;
using Linkivi.Media.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Integrations.Storage;

/// <summary>
/// The object store of the media in Console › Intégrations (administration.md, rules 24 to 27; maquette console-stockage-medias.html):
/// « Tester » proves the bucket, « Enregistrer » keeps the keys and lets browsers read the signed addresses, « Déplacer » moves the files
/// left on the disk. The store does the work through the media module.
/// </summary>
internal sealed class StorageSettings(
    IntegrationsDbContext db, MediaStoreKeysReader keys, IMediaStorageConsole media, ISignedInPerson person, IDataProtectionProvider protection,
    TimeProvider clock)
{
    private const string Key = MediaStoreKeysReader.Key;

    private readonly IDataProtector secrets = protection.CreateProtector(IntegrationReader.Purpose);

    private string Team => person.Account is { IsSuperAdmin: true } account ? account.Email : throw new UnauthorizedAccessException();

    public async Task<StorageFacts> FactsAsync(CancellationToken cancellationToken = default)
    {
        _ = Team;
        var use = await media.UseAsync(cancellationToken).ConfigureAwait(false);
        var events = await db.Events.AsNoTracking().Where(e => e.ProviderKey == Key).OrderByDescending(e => e.At).Take(20)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        if (keys.Server() is { } server)
        {
            return new StorageFacts(ProviderState.Server, server.Address, server.Region, server.Bucket, server.AccessKey, null, null, false, use, events);
        }

        var row = await RowAsync(cancellationToken).ConfigureAwait(false);
        var plugged = row is { HasCredentials: true };
        return new StorageFacts(
            plugged ? ProviderState.Plugged : ProviderState.NotPlugged, row?.Address, row?.Region, row?.Bucket, row?.ClientId, row?.PluggedAt, row?.SecretSavedAt,
            plugged && events.Any(e => e.Action == ProviderAction.BrowsersAllowed && e.At >= row!.PluggedAt),
            use, events);
    }

    /// <summary>« Tester »: asks the store, saves nothing.</summary>
    public async Task<StorageResult> TestAsync(StorageInput input, CancellationToken cancellationToken = default)
    {
        _ = Team;
        if (await KeysOfAsync(input, cancellationToken).ConfigureAwait(false) is not { } typed)
        {
            return new StorageResult(StorageVerdict.Missing);
        }

        if (!IsAddress(typed.Address))
        {
            return new StorageResult(StorageVerdict.AddressInvalid);
        }

        var check = await media.TestAsync(typed, cancellationToken).ConfigureAwait(false);
        return new StorageResult(check.Verdict switch
        {
            ObjectStoreVerdict.Accepted => StorageVerdict.Accepted,
            ObjectStoreVerdict.Unreachable => StorageVerdict.Unreachable,
            ObjectStoreVerdict.Refused => StorageVerdict.Refused,
            ObjectStoreVerdict.BucketMissing => StorageVerdict.BucketMissing,
            ObjectStoreVerdict.BucketPublic => StorageVerdict.BucketPublic,
            _ => StorageVerdict.Failed,
        }, check.Versioned, check.Message);
    }

    /// <summary>« Enregistrer »: tests again, keeps the keys, lets browsers read the signed addresses; new media go to the store at once.</summary>
    public async Task<StorageResult> SaveAsync(StorageInput input, CancellationToken cancellationToken = default)
    {
        var team = Team;
        if (keys.Server() is not null)
        {
            return new StorageResult(StorageVerdict.Missing);
        }

        var test = await TestAsync(input, cancellationToken).ConfigureAwait(false);
        if (test.Verdict != StorageVerdict.Accepted)
        {
            return test;
        }

        var typed = (await KeysOfAsync(input, cancellationToken).ConfigureAwait(false))!;
        var row = await RowAsync(cancellationToken).ConfigureAwait(false);
        var first = row is not { HasCredentials: true };
        var now = clock.GetUtcNow();
        row ??= db.Providers.Add(new PluggedProvider { Key = Key, SignInOn = false, AppsOn = false }).Entity;
        if (Clean(input.SecretKey) is not null || first)
        {
            (row.Secret, row.SecretSavedAt) = (secrets.Protect(typed.SecretKey), now);
            if (!first)
            {
                Journal(ProviderAction.SecretReplaced, team, now);
            }
        }

        (row.Address, row.Region, row.Bucket, row.ClientId, row.Refused, row.CheckedAt) = (typed.Address, typed.Region, typed.Bucket, typed.AccessKey, false, now);
        if (first)
        {
            row.PluggedAt = now;
            Journal(ProviderAction.Plugged, team, now);
        }

        if (await media.PrepareAsync(typed, cancellationToken).ConfigureAwait(false))
        {
            Journal(ProviderAction.BrowsersAllowed, "Linkivi", now.AddMicroseconds(1));
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        media.Reload();
        return test with { Verdict = first ? StorageVerdict.Plugged : StorageVerdict.Saved };
    }

    /// <summary>« Débrancher » (rule 26): only while the store holds no media; the media go back to the server's disk.</summary>
    public async Task<bool> UnplugAsync(CancellationToken cancellationToken = default)
    {
        var team = Team;
        if (!(await FactsAsync(cancellationToken).ConfigureAwait(false)).CanUnplug
            || await RowAsync(cancellationToken).ConfigureAwait(false) is not { } row)
        {
            return false;
        }

        db.Providers.Remove(row);
        Journal(ProviderAction.Unplugged, team, clock.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        media.Reload();
        return true;
    }

    public async Task StartMoveAsync(CancellationToken cancellationToken = default)
    {
        var team = Team;
        await media.StartMoveAsync(cancellationToken).ConfigureAwait(false);
        Journal(ProviderAction.MoveStarted, team, clock.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task PauseMoveAsync(CancellationToken cancellationToken = default)
    {
        var team = Team;
        await media.PauseMoveAsync(cancellationToken).ConfigureAwait(false);
        Journal(ProviderAction.MovePaused, team, clock.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>https, or http to this machine (a local store while developing).</summary>
    internal static bool IsAddress(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.AbsolutePath == "/" && uri.Query.Length == 0
        && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback));

    /// <summary>The typed keys, the saved secret key standing for a blank one; null when one is missing.</summary>
    private async Task<ObjectStoreKeys?> KeysOfAsync(StorageInput input, CancellationToken cancellationToken)
    {
        var secret = Clean(input.SecretKey);
        if (secret is null && await RowAsync(cancellationToken).ConfigureAwait(false) is { HasCredentials: true } row)
        {
            secret = keys.Unprotect(row.Secret!);
        }

        return Clean(input.Address) is { } address && Clean(input.Bucket) is { } bucket && Clean(input.AccessKey) is { } access && secret is not null
            ? new ObjectStoreKeys(address.TrimEnd('/') + "/", Clean(input.Region) ?? MediaStoreKeysReader.DefaultRegion, bucket, access, secret)
            : null;
    }

    private Task<PluggedProvider?> RowAsync(CancellationToken cancellationToken) => db.Providers.SingleOrDefaultAsync(p => p.Key == Key, cancellationToken);

    private static string? Clean(string? typed) => string.IsNullOrWhiteSpace(typed) ? null : typed.Trim();

    private void Journal(ProviderAction action, string by, DateTimeOffset now) =>
        db.Events.Add(new ProviderEvent { Id = Guid.CreateVersion7(), ProviderKey = Key, Action = action, By = by, At = now });
}
