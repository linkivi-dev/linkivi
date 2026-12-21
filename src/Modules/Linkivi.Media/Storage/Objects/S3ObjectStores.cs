using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Linkivi.Media.Contracts;

namespace Linkivi.Media.Storage.Objects;

/// <summary>
/// Stores compatible with S3 (ADR 0041): path-style addresses and no checksums the store did not ask for, as Infomaniak's Public Cloud
/// (OpenStack Swift) and MinIO expect; 15 seconds per call.
/// </summary>
internal sealed class S3ObjectStores(IHttpClientFactory http, TimeProvider clock) : IObjectStores
{
    public const string Client = "Linkivi.ObjectStore";

    public IObjectStore Open(ObjectStoreKeys keys) => new S3ObjectStore(ClientOf(keys), keys.Bucket, IsSecure(keys), clock);

    public async Task<ObjectStoreCheck> CheckAsync(ObjectStoreKeys keys, CancellationToken cancellationToken)
    {
        using var client = ClientOf(keys);
        try
        {
            if (await IsPublicAsync(client, keys.Bucket, cancellationToken).ConfigureAwait(false))
            {
                return new ObjectStoreCheck(ObjectStoreVerdict.BucketPublic);
            }
        }
        catch (Exception error) when (Verdict(error) is { } verdict)
        {
            return new ObjectStoreCheck(verdict, Message: (error as AmazonServiceException)?.ErrorCode);
        }

        var store = new S3ObjectStore(client, keys.Bucket, IsSecure(keys), clock);
        var key = $"{ObjectStores.TestPrefix}{Guid.NewGuid():N}.txt";
        byte[] content = [.. "Linkivi"u8];
        try
        {
            await store.PutAsync(key, new MemoryStream(content), "text/plain", cancellationToken).ConfigureAwait(false);
            try
            {
                var read = await ReadAsync(await store.OpenAsync(key, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
                var link = await store.LinkAsync(key, "text/plain", null, cancellationToken).ConfigureAwait(false);
                using var linked = await http.CreateClient(Client).GetAsync(link, cancellationToken).ConfigureAwait(false);
                if (read is null || !read.SequenceEqual(content) || !linked.IsSuccessStatusCode
                    || !(await linked.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false)).SequenceEqual(content))
                {
                    return new ObjectStoreCheck(ObjectStoreVerdict.Failed, Message: linked.IsSuccessStatusCode ? null : $"HTTP {(int)linked.StatusCode}");
                }
            }
            finally
            {
                await store.DeleteAsync(key, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception error) when (error is IOException or HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return new ObjectStoreCheck(ObjectStoreVerdict.Failed, Message: (error.InnerException as AmazonServiceException)?.ErrorCode);
        }

        return new ObjectStoreCheck(ObjectStoreVerdict.Accepted, await IsVersionedAsync(client, keys.Bucket, cancellationToken).ConfigureAwait(false));
    }

    public async Task<bool> PrepareAsync(ObjectStoreKeys keys, CancellationToken cancellationToken)
    {
        using var client = ClientOf(keys);
        var rule = new CORSRule
        {
            Id = "linkivi",
            AllowedOrigins = ["*"],
            AllowedMethods = ["GET", "HEAD"],
            AllowedHeaders = ["*"],
            ExposeHeaders = ["Content-Length", "Content-Range", "Content-Type", "Accept-Ranges"],
            MaxAgeSeconds = 3600,
        };
        try
        {
            await client.PutCORSConfigurationAsync(
                new PutCORSConfigurationRequest { BucketName = keys.Bucket, Configuration = new CORSConfiguration { Rules = [rule] } }, cancellationToken)
                .ConfigureAwait(false);
            return true;
        }
        catch (Exception error) when (error is AmazonServiceException or AmazonClientException or HttpRequestException)
        {
            return false;
        }
    }

    private static AmazonS3Client ClientOf(ObjectStoreKeys keys) => new(
        new BasicAWSCredentials(keys.AccessKey, keys.SecretKey),
        new AmazonS3Config
        {
            ServiceURL = keys.Address,
            AuthenticationRegion = keys.Region,
            ForcePathStyle = true,
            Timeout = TimeSpan.FromSeconds(15),
            MaxErrorRetry = 1,
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        });

    private static bool IsSecure(ObjectStoreKeys keys) => keys.Address.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    /// <summary>A bucket that anyone, or any account of the store, may read (its access list); also proves the bucket and the keys.</summary>
    private static async Task<bool> IsPublicAsync(AmazonS3Client client, string bucket, CancellationToken cancellationToken)
    {
        try
        {
            var acl = await client.GetBucketAclAsync(new GetBucketAclRequest { BucketName = bucket }, cancellationToken).ConfigureAwait(false);
            return acl.Grants?.Any(g => g.Grantee?.URI is { } uri
                && (uri.EndsWith("/AllUsers", StringComparison.Ordinal) || uri.EndsWith("/AuthenticatedUsers", StringComparison.Ordinal))) ?? false;
        }
        catch (AmazonS3Exception error) when (error.StatusCode == HttpStatusCode.NotImplemented)
        {
            await client.ListObjectsV2Async(new ListObjectsV2Request { BucketName = bucket, MaxKeys = 1 }, cancellationToken).ConfigureAwait(false);
            return false;
        }
    }

    private static async Task<bool> IsVersionedAsync(AmazonS3Client client, string bucket, CancellationToken cancellationToken)
    {
        try
        {
            var versioning = await client.GetBucketVersioningAsync(new GetBucketVersioningRequest { BucketName = bucket }, cancellationToken).ConfigureAwait(false);
            return versioning.VersioningConfig?.Status == VersionStatus.Enabled;
        }
        catch (Exception error) when (error is AmazonServiceException or AmazonClientException or HttpRequestException)
        {
            return false;
        }
    }

    private static ObjectStoreVerdict? Verdict(Exception error) => error switch
    {
        AmazonS3Exception { ErrorCode: "NoSuchBucket" } or AmazonS3Exception { StatusCode: HttpStatusCode.NotFound } => ObjectStoreVerdict.BucketMissing,
        AmazonS3Exception { StatusCode: HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized } => ObjectStoreVerdict.Refused,
        AmazonServiceException => ObjectStoreVerdict.Failed,
        AmazonClientException or HttpRequestException or TaskCanceledException => ObjectStoreVerdict.Unreachable,
        _ => null,
    };

    private static async Task<byte[]?> ReadAsync(Stream? stream, CancellationToken cancellationToken)
    {
        if (stream is null)
        {
            return null;
        }

        await using (stream)
        {
            using var copy = new MemoryStream();
            await stream.CopyToAsync(copy, cancellationToken).ConfigureAwait(false);
            return copy.ToArray();
        }
    }
}
