using System.Security.Cryptography;
using Linkivi.Integrations.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Linkivi.Integrations;

/// <summary>What the other modules read (ADR 0035): the credentials in effect and whether a use is on.</summary>
internal sealed partial class IntegrationReader(IntegrationsDbContext db, ServerSettings server, IDataProtectionProvider protection, ILogger<IntegrationReader> logger)
    : IIntegrations
{
    /// <summary>The purpose of the protector of the secrets: the console writes them with it.</summary>
    public const string Purpose = "Linkivi.Integrations.Secret";

    private readonly IDataProtector secrets = protection.CreateProtector(Purpose);

    public async Task<ProviderCredentials?> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        if (ProviderCatalog.Find(key) is null)
        {
            return null;
        }

        if (server.For(key) is { } configured)
        {
            return configured;
        }

        var row = await FindAsync(key, cancellationToken).ConfigureAwait(false);
        if (row is not { HasCredentials: true })
        {
            return null;
        }

        try
        {
            return new ProviderCredentials(row.ClientId!, secrets.Unprotect(row.Secret!), row.TeamId, row.KeyId);
        }
        catch (CryptographicException e)
        {
            LogUnreadable(logger, key, e);
            return null;
        }
    }

    public async Task<bool> IsOnAsync(string key, ProviderUse use, CancellationToken cancellationToken = default)
    {
        if (ProviderCatalog.Find(key) is not { } provider || (use == ProviderUse.SignIn ? !provider.SignIn : !provider.Apps))
        {
            return false;
        }

        var row = await FindAsync(key, cancellationToken).ConfigureAwait(false);
        var plugged = server.For(key) is not null || row is { HasCredentials: true };
        return plugged && (row is null || (use == ProviderUse.SignIn ? row.SignInOn : row.AppsOn));
    }

    public string Callback(string key, string origin, ProviderUse use = ProviderUse.SignIn) =>
        use == ProviderUse.Apps && ProviderCatalog.Find(key) is { AppsCallbackPath: not null } apps ? server.AppsCallback(apps, origin)!
        : server.Callback(ProviderCatalog.Find(key)
            ?? (Added.AddedProvider.IsAdded(key) ? Added.AddedDirectory.Shell(key) : throw new ArgumentException($"Unknown provider {key}.", nameof(key))), origin);

    private Task<PluggedProvider?> FindAsync(string key, CancellationToken cancellationToken) =>
        db.Providers.AsNoTracking().SingleOrDefaultAsync(p => p.Key == key, cancellationToken);

    [LoggerMessage(Level = LogLevel.Error, Message = "The secret of the provider {Key} can no longer be read (Data Protection keys lost?).")]
    private static partial void LogUnreadable(ILogger logger, string key, Exception exception);
}
