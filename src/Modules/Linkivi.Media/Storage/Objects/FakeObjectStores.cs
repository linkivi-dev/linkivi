using Linkivi.Media.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Linkivi.Media.Storage.Objects;

/// <summary>
/// The object store of the tests and the demo (<c>Media:ObjectStore</c> = « Fake », ADR 0041): a folder next to the media, with signed
/// addresses served by Linkivi itself. Keys decide the answer of « Tester »: an address with « down » does not answer, an access key
/// starting with « refuse » is refused, a bucket starting with « missing » does not exist, with « public » is public, containing
/// « versioned » keeps versions; « nocors » refuses the rule of the browsers.
/// </summary>
internal sealed class FakeObjectStores(DiskMediaStorage disk, IDataProtectionProvider protection, TimeProvider clock) : IObjectStores
{
    public const string LinkPath = "/media/store";

    private readonly ITimeLimitedDataProtector links = protection.CreateProtector("Linkivi.Media.FakeStore").ToTimeLimitedDataProtector();

    public IObjectStore Open(ObjectStoreKeys keys) => new FakeObjectStore(FolderOf(keys.Bucket), keys.Bucket, links, clock);

    public async Task<ObjectStoreCheck> CheckAsync(ObjectStoreKeys keys, CancellationToken cancellationToken)
    {
        await Task.Yield();
        return keys switch
        {
            _ when keys.Address.Contains("down", StringComparison.OrdinalIgnoreCase) => new ObjectStoreCheck(ObjectStoreVerdict.Unreachable),
            _ when keys.AccessKey.StartsWith("refuse", StringComparison.OrdinalIgnoreCase) => new ObjectStoreCheck(ObjectStoreVerdict.Refused, Message: "InvalidAccessKeyId"),
            _ when keys.Bucket.StartsWith("missing", StringComparison.OrdinalIgnoreCase) => new ObjectStoreCheck(ObjectStoreVerdict.BucketMissing, Message: "NoSuchBucket"),
            _ when keys.Bucket.StartsWith("public", StringComparison.OrdinalIgnoreCase) => new ObjectStoreCheck(ObjectStoreVerdict.BucketPublic),
            _ => new ObjectStoreCheck(ObjectStoreVerdict.Accepted, keys.Bucket.Contains("versioned", StringComparison.OrdinalIgnoreCase)),
        };
    }

    public Task<bool> PrepareAsync(ObjectStoreKeys keys, CancellationToken cancellationToken) =>
        Task.FromResult(!keys.Bucket.Contains("nocors", StringComparison.OrdinalIgnoreCase));

    /// <summary>The signed addresses of the fake store; a link out of date is not found.</summary>
    public void Map(IEndpointRouteBuilder endpoints) => endpoints.MapGet(LinkPath + "/{token}", (string token, HttpContext http) =>
    {
        string[] parts;
        try
        {
            parts = links.Unprotect(token).Split('\n');
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return Results.NotFound();
        }

        var path = FakeObjectStore.PathOf(FolderOf(parts[0]), parts[1]);
        if (!File.Exists(path))
        {
            return Results.NotFound();
        }

        http.Response.Headers.CacheControl = ObjectStores.CacheControl;
        http.Response.Headers.AccessControlAllowOrigin = "*";
        return Results.File(path, parts[2], fileDownloadName: parts[3].Length > 0 ? parts[3] : null, enableRangeProcessing: true);
    }).AllowAnonymous().WithMetadata(Linkivi.Accounts.Contracts.WithoutSignedInPerson.Instance);

    private string FolderOf(string bucket) => Path.Combine(disk.Root, ".fake-store", bucket);
}

internal sealed class FakeObjectStore(string folder, string bucket, ITimeLimitedDataProtector links, TimeProvider clock) : IObjectStore
{
    public static string PathOf(string folder, string key)
    {
        var path = Path.GetFullPath(Path.Combine(folder, key));
        return path.StartsWith(Path.GetFullPath(folder) + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            ? path
            : throw new ArgumentException("The key leaves the bucket.", nameof(key));
    }

    public async Task PutAsync(string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        var path = PathOf(folder, key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var file = File.Create(path);
        await content.CopyToAsync(file, cancellationToken).ConfigureAwait(false);
    }

    public Task<Stream?> OpenAsync(string key, CancellationToken cancellationToken)
    {
        var path = PathOf(folder, key);
        return Task.FromResult<Stream?>(File.Exists(path) ? File.OpenRead(path) : null);
    }

    public Task<long?> SizeAsync(string key, CancellationToken cancellationToken)
    {
        var file = new FileInfo(PathOf(folder, key));
        return Task.FromResult(file.Exists ? file.Length : (long?)null);
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        File.Delete(PathOf(folder, key));
        return Task.CompletedTask;
    }

    public Task DeleteAllAsync(string prefix, CancellationToken cancellationToken)
    {
        var target = PathOf(folder, prefix.TrimEnd('/'));
        if (Directory.Exists(target))
        {
            Directory.Delete(target, recursive: true);
        }

        return Task.CompletedTask;
    }

    public Task<bool> AnyAsync(CancellationToken cancellationToken) => Task.FromResult(
        Directory.Exists(folder) && Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Any(f => !Path.GetRelativePath(folder, f).Replace('\\', '/').StartsWith(ObjectStores.TestPrefix, StringComparison.Ordinal)));

    public Task<Uri> LinkAsync(string key, string contentType, string? downloadName, CancellationToken cancellationToken) => Task.FromResult(new Uri(
        $"{FakeObjectStores.LinkPath}/{links.Protect($"{bucket}\n{key}\n{contentType}\n{downloadName}", clock.GetUtcNow().Add(ObjectStores.LinkLife))}",
        UriKind.Relative));
}
