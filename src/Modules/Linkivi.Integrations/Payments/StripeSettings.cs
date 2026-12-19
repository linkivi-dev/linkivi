using System.Security.Cryptography;
using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Integrations.Payments;

/// <summary>
/// Stripe in Console › Intégrations (administration.md, rule 19; maquette console-integrations-stripe.html): only the secret key is typed;
/// « Enregistrer » creates the webhook and the customer portal at Stripe. Another account or mode waits until no subscription runs.
/// </summary>
internal sealed class StripeSettings(
    IntegrationsDbContext db, ServerSettings server, IStripeAccount stripe, ICardSubscriptions subscriptions, ISignedInPerson person,
    IDataProtectionProvider protection, TimeProvider clock)
{
    private readonly IDataProtector secrets = protection.CreateProtector(IntegrationReader.Purpose);

    private string Team => person.Account is { IsSuperAdmin: true } account ? account.Email : throw new UnauthorizedAccessException();

    private static ShippedProvider Provider => ProviderCatalog.Find(PaymentKeysReader.Key)!;

    /// <summary>The facts of the window (frame C): account, mode, webhook, subscriptions that run.</summary>
    public async Task<StripeFacts> FactsAsync(CancellationToken cancellationToken = default)
    {
        _ = Team;
        var row = await RowAsync(cancellationToken).ConfigureAwait(false);
        var running = await subscriptions.RunningAsync(cancellationToken).ConfigureAwait(false);
        var serverKey = server.Stripe()?.SecretKey;
        return new StripeFacts(row?.ClientId, row?.AccountName, serverKey is null ? row?.Live ?? false : StripeKey.IsLive(serverKey), row?.WebhookCreatedAt,
            row?.LastNoticeAt, row?.PortalId is not null, running);
    }

    /// <summary>« Tester »: asks Stripe, saves nothing but the state of a key already saved and tested as it is.</summary>
    public async Task<StripeResult> TestAsync(string? typed, CancellationToken cancellationToken = default)
    {
        _ = Team;
        var row = await RowAsync(cancellationToken).ConfigureAwait(false);
        var key = Clean(typed) ?? (row is { HasCredentials: true } ? Saved(row.Secret!) : null);
        if (key is null)
        {
            return new StripeResult(StripeVerdict.Missing);
        }

        if (StripeKey.IsPublishable(key) || !StripeKey.IsSecret(key))
        {
            return new StripeResult(StripeKey.IsPublishable(key) ? StripeVerdict.Publishable : StripeVerdict.NotSecret);
        }

        var check = await stripe.CheckAsync(key, cancellationToken).ConfigureAwait(false);
        if (check.Outcome != StripeOutcome.Accepted)
        {
            var refused = check.Outcome == StripeOutcome.Refused;
            if (refused && typed is null && row is not null)
            {
                await MarkAsync(row, refused: true, cancellationToken).ConfigureAwait(false);
            }

            return new StripeResult(refused ? StripeVerdict.Refused : StripeVerdict.Unreachable, Message: check.Message);
        }

        var live = StripeKey.IsLive(key);
        var changes = row is { HasCredentials: true } && (row.ClientId != check.AccountId || row.Live != live);
        var running = changes ? await subscriptions.RunningAsync(cancellationToken).ConfigureAwait(false) : 0;
        var result = new StripeResult(running > 0 ? StripeVerdict.Blocked : StripeVerdict.Accepted, check.AccountId, check.AccountName, live, changes, running);
        if (typed is null && row is { HasCredentials: true, WebhookId: { } webhook })
        {
            var exists = await stripe.WebhookExistsAsync(key, webhook, cancellationToken).ConfigureAwait(false);
            await MarkAsync(row, refused: !exists, cancellationToken).ConfigureAwait(false);
            return exists ? result : result with { Verdict = StripeVerdict.WebhookMissing };
        }

        return result;
    }

    /// <summary>« Enregistrer »: tests again, then creates what is missing at Stripe (webhook, portal) and keeps the key.</summary>
    public async Task<StripeResult> SaveAsync(string? typed, string origin, CancellationToken cancellationToken = default)
    {
        var team = Team;
        var test = await TestAsync(typed, cancellationToken).ConfigureAwait(false);
        if (test.Verdict is not (StripeVerdict.Accepted or StripeVerdict.WebhookMissing))
        {
            return test;
        }

        var row = await RowAsync(cancellationToken).ConfigureAwait(false);
        var first = row is not { HasCredentials: true };
        var key = Clean(typed) ?? Saved(row!.Secret!)!;
        var now = clock.GetUtcNow();
        if (row is { WebhookId: { } old } && (test.Changes || test.Verdict == StripeVerdict.WebhookMissing))
        {
            await stripe.DeleteWebhookAsync(Saved(row.Secret!) ?? key, old, cancellationToken).ConfigureAwait(false);
            row.WebhookId = null;
        }

        row ??= db.Providers.Add(new PluggedProvider { Key = PaymentKeysReader.Key, SignInOn = false, AppsOn = false }).Entity;
        if (row.WebhookId is null)
        {
            var (id, signing) = await stripe.CreateWebhookAsync(key, server.Callback(Provider, origin), cancellationToken).ConfigureAwait(false);
            (row.WebhookId, row.SigningSecret, row.WebhookCreatedAt) = (id, secrets.Protect(signing), now);
            row.PortalId = await stripe.CreatePortalAsync(key, cancellationToken).ConfigureAwait(false);
            Journal(ProviderAction.WebhookCreated, "Linkivi", now);
        }

        if (Clean(typed) is { } secret)
        {
            (row.Secret, row.SecretSavedAt) = (secrets.Protect(secret), now);
            if (!first)
            {
                Journal(ProviderAction.SecretReplaced, team, now);
            }
        }

        (row.ClientId, row.AccountName, row.Live, row.Refused, row.CheckedAt) = (test.AccountId, test.AccountName, test.Live, false, now);
        if (first)
        {
            row.PluggedAt = now;
            Journal(ProviderAction.Plugged, team, now);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return test with { Verdict = first ? StripeVerdict.Plugged : StripeVerdict.Accepted };
    }

    /// <summary>« Débrancher » (section 4): refused while subscriptions run; otherwise the webhook leaves Stripe and the key Linkivi.</summary>
    public async Task<int> UnplugAsync(CancellationToken cancellationToken = default)
    {
        var team = Team;
        var running = await subscriptions.RunningAsync(cancellationToken).ConfigureAwait(false);
        if (running > 0 || server.Stripe() is not null || await RowAsync(cancellationToken).ConfigureAwait(false) is not { HasCredentials: true } row)
        {
            return running;
        }

        if (row.WebhookId is { } webhook && Saved(row.Secret!) is { } key)
        {
            await stripe.DeleteWebhookAsync(key, webhook, cancellationToken).ConfigureAwait(false);
        }

        db.Providers.Remove(row);
        Journal(ProviderAction.Unplugged, team, clock.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return 0;
    }

    private Task<PluggedProvider?> RowAsync(CancellationToken cancellationToken) =>
        db.Providers.SingleOrDefaultAsync(p => p.Key == PaymentKeysReader.Key, cancellationToken);

    private async Task MarkAsync(PluggedProvider row, bool refused, CancellationToken cancellationToken)
    {
        if (row.HasCredentials)
        {
            (row.Refused, row.CheckedAt) = (refused, clock.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private string? Saved(string protectedKey)
    {
        try
        {
            return secrets.Unprotect(protectedKey);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static string? Clean(string? typed) => string.IsNullOrWhiteSpace(typed) ? null : typed.Trim();

    private void Journal(ProviderAction action, string by, DateTimeOffset now) =>
        db.Events.Add(new ProviderEvent { Id = Guid.CreateVersion7(), ProviderKey = PaymentKeysReader.Key, Action = action, By = by, At = now });
}

internal enum StripeVerdict
{
    Plugged,
    Accepted,
    Missing,

    /// <summary>The publishable key (pk_…) was pasted.</summary>
    Publishable,

    NotSecret,
    Refused,
    Unreachable,

    /// <summary>Another account or mode while subscriptions run with the key in place (frame E).</summary>
    Blocked,

    /// <summary>The key is fine but the webhook Linkivi created is gone: « Enregistrer » creates it again.</summary>
    WebhookMissing,
}

/// <summary>Stripe's verdict on a key, with the account it opens and whether it changes the account or the mode in place.</summary>
internal sealed record StripeResult(
    StripeVerdict Verdict, string? AccountId = null, string? AccountName = null, bool Live = false, bool Changes = false, int Running = 0,
    string? Message = null);

/// <summary>What the window shows of the Stripe in place (frame C).</summary>
public sealed record StripeFacts(
    string? AccountId, string? AccountName, bool Live, DateTimeOffset? WebhookCreatedAt, DateTimeOffset? LastNoticeAt, bool Portal, int Running);
