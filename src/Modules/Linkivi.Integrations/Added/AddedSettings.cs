using Linkivi.Accounts.Contracts;
using Linkivi.Integrations.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Integrations.Added;

/// <summary>
/// « Ajouter un fournisseur » in the console (administration.md, rule 17; ADR 0035), for the Linkivi team only. « Tester » saves what was
/// typed (a draft for a new provider, a trial apart from the settings in service for one already added) and sends the team to a real
/// sign-in; « Ajouter » and « Enregistrer » need that test to have read an id and an address with the same settings.
/// </summary>
internal sealed class AddedSettings(
    IntegrationsDbContext db, IProviderDiscovery discovery, IProviderIdentities identities, ISignedInPerson person, IDataProtectionProvider protection,
    TimeProvider clock)
{
    /// <summary>A draft left without « Ajouter » nor « Annuler » is forgotten after a day.</summary>
    private static readonly TimeSpan DraftLife = TimeSpan.FromDays(1);

    private readonly IDataProtector secrets = protection.CreateProtector(IntegrationReader.Purpose);

    private string Team => person.Account is { IsSuperAdmin: true } account ? account.Email : throw new UnauthorizedAccessException();

    public async Task<IReadOnlyList<AddedLine>> ListAsync(CancellationToken cancellationToken = default)
    {
        _ = Team;
        var rows = await db.AddedProviders.AsNoTracking().Where(a => a.AddedAt != null).OrderBy(a => a.Name).ToListAsync(cancellationToken).ConfigureAwait(false);
        var plugged = await db.Providers.AsNoTracking().Where(p => p.Key.StartsWith(AddedProvider.KeyPrefix)).ToDictionaryAsync(p => p.Key, cancellationToken)
            .ConfigureAwait(false);
        return [.. rows.Select(r => new AddedLine(r, plugged.GetValueOrDefault(r.Key)?.SignInOn ?? true))];
    }

    /// <summary>The window of a provider: its trial when one is being tested, else its saved settings.</summary>
    public async Task<AddedDetails?> DetailsAsync(string key, CancellationToken cancellationToken = default)
    {
        _ = Team;
        if (await db.AddedProviders.AsNoTracking().SingleOrDefaultAsync(a => a.Key == key, cancellationToken).ConfigureAwait(false) is not { } row)
        {
            return null;
        }

        var plugged = await db.Providers.AsNoTracking().SingleOrDefaultAsync(p => p.Key == key, cancellationToken).ConfigureAwait(false);
        var count = row.AddedAt is null ? 0 : await identities.CountAsync(key, cancellationToken).ConfigureAwait(false);
        if (AddedTrial.Read(row) is { } trial)
        {
            trial.Settings.AddedAt = row.AddedAt;
            return new AddedDetails(trial.Settings, trial.ClientId, true, trial.SignIn, count, Trying: true);
        }

        return new AddedDetails(row, plugged?.ClientId, plugged is { HasCredentials: true }, plugged?.SignInOn ?? true, count);
    }

    /// <summary>The key a new provider gets: « custom-&lt;n&gt; », after every key ever used (journal included). Old drafts are forgotten.</summary>
    public async Task<string> NextKeyAsync(CancellationToken cancellationToken = default)
    {
        _ = Team;
        var old = clock.GetUtcNow() - DraftLife;
        var stale = await db.AddedProviders.Where(a => a.AddedAt == null && a.UpdatedAt < old).Select(a => a.Key).ToListAsync(cancellationToken).ConfigureAwait(false);
        await ForgetAsync(stale, cancellationToken).ConfigureAwait(false);
        var keys = await db.AddedProviders.Select(a => a.Key).Union(db.Events.Select(e => e.ProviderKey)).Union(db.Providers.Select(p => p.Key))
            .Where(k => k.StartsWith(AddedProvider.KeyPrefix)).ToListAsync(cancellationToken).ConfigureAwait(false);
        var last = keys.Select(k => int.TryParse(k.AsSpan(AddedProvider.KeyPrefix.Length), out var n) ? n : 0).DefaultIfEmpty(0).Max();
        return AddedProvider.KeyPrefix + (last + 1);
    }

    /// <summary>« Tester »: checks and saves what was typed; the caller then sends the browser to the test sign-in.</summary>
    public async Task<AddedResult> TestAsync(AddedInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        _ = Team;
        var (row, plugged) = await LoadAsync(input.Key, cancellationToken).ConfigureAwait(false);
        var trial = row is null ? null : AddedTrial.Read(row);
        var errors = AddedRules.Check(input, hasSecret: plugged is { HasCredentials: true } || trial?.Secret is not null);
        if (errors.Count > 0)
        {
            return new AddedResult(AddedOutcome.Invalid, input.Key, errors);
        }

        Discovered? found = null;
        if (input.Protocol == AddedProtocol.OpenIdConnect
            && (found = await discovery.ReadAsync(SafeAddress.Check(input.Discovery)!, cancellationToken).ConfigureAwait(false)) is null)
        {
            return new AddedResult(AddedOutcome.DiscoveryFailed, input.Key, ["Discovery"]);
        }

        var now = clock.GetUtcNow();
        var secret = input.Secret is { Length: > 0 } typed ? secrets.Protect(typed) : null;
        if (row is { AddedAt: not null })
        {
            var tried = AddedTrial.Copy(trial?.Settings ?? row);
            AddedRules.Apply(tried, input, found);
            Untested(tried);
            row.Trial = new AddedTrial(tried, input.ClientId!.Trim(), secret ?? trial?.Secret, input.SignIn).Write();
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return new AddedResult(AddedOutcome.Testing, row.Key);
        }

        var key = row?.Key ?? (AddedProvider.IsAdded(input.Key) ? input.Key! : await NextKeyAsync(cancellationToken).ConfigureAwait(false));
        row ??= db.AddedProviders.Add(new AddedProvider { Key = key, Name = "", AuthorizeAddress = "", TokenAddress = "" }).Entity;
        AddedRules.Apply(row, input, found);
        Untested(row);
        row.UpdatedAt = now;
        plugged ??= db.Providers.Add(new PluggedProvider { Key = key, PluggedAt = now }).Entity;
        (plugged.ClientId, plugged.SignInOn) = (input.ClientId!.Trim(), input.SignIn);
        if (secret is not null)
        {
            (plugged.Secret, plugged.SecretSavedAt) = (secret, now);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException) when (db.Entry(row).State == EntityState.Added)
        {
            return new AddedResult(AddedOutcome.Busy, input.Key);
        }

        return new AddedResult(AddedOutcome.Testing, key);
    }

    /// <summary>
    /// « Ajouter » or « Enregistrer »: the name, the logo and the switch, with the settings tested. Anything technical typed since the test
    /// asks for a new test; a provider already added may also keep its saved settings, its trial forgotten.
    /// </summary>
    public async Task<AddedResult> SaveAsync(AddedInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var team = Team;
        var (row, plugged) = await LoadAsync(input.Key, cancellationToken).ConfigureAwait(false);
        if (row is null || plugged is null)
        {
            return new AddedResult(AddedOutcome.NeedsTest, input.Key);
        }

        var errors = AddedRules.Check(input, hasSecret: true);
        if (errors.Count > 0)
        {
            return new AddedResult(AddedOutcome.Invalid, row.Key, errors);
        }

        var now = clock.GetUtcNow();
        var trial = AddedTrial.Read(row);
        if (trial is not null && Same(trial.Settings, trial.ClientId, input) && trial.Settings.TestPassed)
        {
            trial.Onto(row);
            Credentials(plugged, trial, team, now);
        }
        else if (!(row.AddedAt is not null ? Same(row, plugged.ClientId, input) : Same(row, plugged.ClientId, input) && row.TestPassed))
        {
            return new AddedResult(AddedOutcome.NeedsTest, row.Key);
        }

        row.Trial = null;
        row.Name = input.Name!.Trim();
        if (input.Logo is { } logo)
        {
            (row.LogoType, row.Logo) = LogoFile.Read(logo)!.Value;
        }

        var first = row.AddedAt is null;
        if (plugged.SignInOn != input.SignIn && !first)
        {
            Journal(row.Key, input.SignIn ? ProviderAction.SignInOn : ProviderAction.SignInOff, team, now);
        }

        (plugged.SignInOn, row.UpdatedAt) = (input.SignIn, now);
        if (first)
        {
            row.AddedAt = now;
            Journal(row.Key, ProviderAction.Added, team, now);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new AddedResult(first ? AddedOutcome.Added : AddedOutcome.Saved, row.Key);
    }

    /// <summary>The identity the team's test sign-in read, or none when it failed: on the trial when there is one.</summary>
    public async Task RecordTestAsync(string key, ProviderIdentity? identity, CancellationToken cancellationToken = default)
    {
        _ = Team;
        if (await db.AddedProviders.SingleOrDefaultAsync(a => a.Key == key, cancellationToken).ConfigureAwait(false) is not { } row)
        {
            return;
        }

        var trial = AddedTrial.Read(row);
        var tested = trial?.Settings ?? row;
        tested.TestedAt = clock.GetUtcNow();
        (tested.TestedSubject, tested.TestedEmail, tested.TestedVerified, tested.TestedName) = identity is null
            ? (null, null, false, null)
            : (Cut(identity.Subject, AddedProvider.FieldMaxLength), Cut(identity.Email, ProviderEvent.ByMaxLength), identity.EmailVerified,
                Cut(identity.Name, AddedProvider.FieldMaxLength));
        if (trial is not null)
        {
            row.Trial = trial.Write();
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>« Annuler »: nothing of a draft is kept; a provider already added forgets its trial and keeps its saved settings.</summary>
    public async Task CancelAsync(string? key, CancellationToken cancellationToken = default)
    {
        _ = Team;
        if (key is null)
        {
            return;
        }

        if (await db.AddedProviders.AnyAsync(a => a.Key == key && a.AddedAt == null, cancellationToken).ConfigureAwait(false))
        {
            await ForgetAsync([key], cancellationToken).ConfigureAwait(false);
            return;
        }

        await db.AddedProviders.Where(a => a.Key == key).ExecuteUpdateAsync(s => s.SetProperty(a => a.Trial, (string?)null), cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// « Supprimer le fournisseur »: the identities linked to it are erased first, the accounts stay; then its button goes, and the journal
    /// keeps its key, never given again.
    /// </summary>
    public async Task<bool> DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        var team = Team;
        if (!await db.AddedProviders.AnyAsync(a => a.Key == key && a.AddedAt != null, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await identities.ForgetAsync(key, cancellationToken).ConfigureAwait(false);
        Journal(key, ProviderAction.Deleted, team, clock.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await ForgetAsync([key], cancellationToken).ConfigureAwait(false);
        return true;
    }

    private void Credentials(PluggedProvider plugged, AddedTrial trial, string team, DateTimeOffset now)
    {
        if (plugged.ClientId != trial.ClientId)
        {
            plugged.ClientId = trial.ClientId;
            Journal(plugged.Key, ProviderAction.ClientIdChanged, team, now);
        }

        if (trial.Secret is { } secret)
        {
            (plugged.Secret, plugged.SecretSavedAt) = (secret, now);
            Journal(plugged.Key, ProviderAction.SecretReplaced, team, now);
        }
    }

    private static bool Same(AddedProvider settings, string? clientId, AddedInput input) =>
        !AddedRules.Changed(settings, input) && input.Secret is not { Length: > 0 } && clientId == input.ClientId?.Trim();

    private static void Untested(AddedProvider row) =>
        (row.TestedAt, row.TestedSubject, row.TestedEmail, row.TestedVerified, row.TestedName) = (null, null, null, false, null);

    private async Task ForgetAsync(List<string> keys, CancellationToken cancellationToken)
    {
        if (keys.Count == 0)
        {
            return;
        }

        await db.AddedProviders.Where(a => keys.Contains(a.Key)).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.Providers.Where(p => keys.Contains(p.Key)).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<(AddedProvider?, PluggedProvider?)> LoadAsync(string? key, CancellationToken cancellationToken) =>
        AddedProvider.IsAdded(key)
            ? (await db.AddedProviders.SingleOrDefaultAsync(a => a.Key == key, cancellationToken).ConfigureAwait(false),
               await db.Providers.SingleOrDefaultAsync(p => p.Key == key, cancellationToken).ConfigureAwait(false))
            : (null, null);

    private void Journal(string key, ProviderAction action, string team, DateTimeOffset now) =>
        db.Events.Add(new ProviderEvent { Id = Guid.CreateVersion7(), ProviderKey = key, Action = action, By = team, At = now });

    private static string? Cut(string? text, int length) => text is null ? null : text.Length <= length ? text : text[..length];
}
