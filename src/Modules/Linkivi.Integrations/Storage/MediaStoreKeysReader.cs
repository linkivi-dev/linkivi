using System.Security.Cryptography;
using Linkivi.Integrations.Contracts;
using Linkivi.Media.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Linkivi.Integrations.Storage;

/// <summary>
/// What the media module reads (ADR 0041): the object store of the server's configuration when it gives one (<c>Storage:S3:Address</c>,
/// <c>Region</c>, <c>Bucket</c>, <c>AccessKey</c>, <c>SecretKey</c>), otherwise the console's.
/// </summary>
internal sealed class MediaStoreKeysReader(IntegrationsDbContext db, IConfiguration configuration, IDataProtectionProvider protection) : IMediaStoreKeys
{
    public const string Key = "storage";

    public const string Variables = "Storage__S3__Address, Storage__S3__Region, Storage__S3__Bucket, Storage__S3__AccessKey, Storage__S3__SecretKey";

    public const string DefaultRegion = "us-east-1";

    private readonly IDataProtector secrets = protection.CreateProtector(IntegrationReader.Purpose);

    /// <summary>The keys of the server's configuration, all of them or none.</summary>
    public ObjectStoreKeys? Server()
    {
        var section = configuration.GetSection("Storage:S3");
        return Value(section["Address"]) is { } address && Value(section["Bucket"]) is { } bucket && Value(section["AccessKey"]) is { } access
            && Value(section["SecretKey"]) is { } secret
            ? new ObjectStoreKeys(address, Value(section["Region"]) ?? DefaultRegion, bucket, access, secret)
            : null;
    }

    public async Task<ObjectStoreKeys?> GetAsync(CancellationToken cancellationToken = default)
    {
        if (Server() is { } configured)
        {
            return configured;
        }

        var row = await db.Providers.AsNoTracking().SingleOrDefaultAsync(p => p.Key == Key, cancellationToken).ConfigureAwait(false);
        return row is { HasCredentials: true, Address: { } address, Bucket: { } bucket } && Unprotect(row.Secret!) is { } secret
            ? new ObjectStoreKeys(address, row.Region ?? DefaultRegion, bucket, row.ClientId!, secret)
            : null;
    }

    public string? Unprotect(string protectedSecret)
    {
        try
        {
            return secrets.Unprotect(protectedSecret);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static string? Value(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
