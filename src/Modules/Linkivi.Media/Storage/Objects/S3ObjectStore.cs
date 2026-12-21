using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;

namespace Linkivi.Media.Storage.Objects;

/// <summary>A bucket of a store compatible with S3, such as Infomaniak's Public Cloud (ADR 0041).</summary>
internal sealed class S3ObjectStore(IAmazonS3 client, string bucket, bool secure, TimeProvider clock) : IObjectStore
{
    public async Task PutAsync(string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        var request = new PutObjectRequest
        {
            BucketName = bucket,
            Key = key,
            InputStream = content,
            AutoCloseStream = false,
            ContentType = contentType,
            UseChunkEncoding = false,
            DisablePayloadSigning = secure,
        };
        await GuardAsync(() => client.PutObjectAsync(request, cancellationToken)).ConfigureAwait(false);
    }

    public async Task<Stream?> OpenAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            var response = await client.GetObjectAsync(bucket, key, cancellationToken).ConfigureAwait(false);
            return response.ResponseStream;
        }
        catch (AmazonS3Exception error) when (error.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
        catch (Exception error) when (error is AmazonServiceException or AmazonClientException or HttpRequestException)
        {
            throw new IOException("The object store did not give the file.", error);
        }
    }

    public async Task<long?> SizeAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            var response = await client.GetObjectMetadataAsync(bucket, key, cancellationToken).ConfigureAwait(false);
            return response.Headers.ContentLength;
        }
        catch (AmazonS3Exception error) when (error.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
        catch (Exception error) when (error is AmazonServiceException or AmazonClientException or HttpRequestException)
        {
            throw new IOException("The object store did not answer.", error);
        }
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken) =>
        GuardAsync(() => client.DeleteObjectAsync(bucket, key, cancellationToken));

    public async Task DeleteAllAsync(string prefix, CancellationToken cancellationToken)
    {
        while (true)
        {
            var page = await GuardAsync(() => client.ListObjectsV2Async(new ListObjectsV2Request { BucketName = bucket, Prefix = prefix, MaxKeys = 1000 }, cancellationToken))
                .ConfigureAwait(false);
            if (page.S3Objects is not { Count: > 0 } objects)
            {
                return;
            }

            await GuardAsync(() => client.DeleteObjectsAsync(
                new DeleteObjectsRequest { BucketName = bucket, Objects = objects.Select(o => new KeyVersion { Key = o.Key }).ToList() }, cancellationToken))
                .ConfigureAwait(false);
        }
    }

    public async Task<bool> AnyAsync(CancellationToken cancellationToken)
    {
        var page = await GuardAsync(() => client.ListObjectsV2Async(new ListObjectsV2Request { BucketName = bucket, MaxKeys = 2 }, cancellationToken))
            .ConfigureAwait(false);
        return page.S3Objects?.Any(o => !o.Key.StartsWith(ObjectStores.TestPrefix, StringComparison.Ordinal)) ?? false;
    }

    public async Task<Uri> LinkAsync(string key, string contentType, string? downloadName, CancellationToken cancellationToken)
    {
        var request = new GetPreSignedUrlRequest
        {
            BucketName = bucket,
            Key = key,
            Verb = HttpVerb.GET,
            Expires = clock.GetUtcNow().Add(ObjectStores.LinkLife).UtcDateTime,
            Protocol = secure ? Protocol.HTTPS : Protocol.HTTP,
        };
        request.ResponseHeaderOverrides.ContentType = contentType;
        request.ResponseHeaderOverrides.CacheControl = ObjectStores.CacheControl;
        if (downloadName is not null)
        {
            request.ResponseHeaderOverrides.ContentDisposition = ObjectStores.ContentDisposition(downloadName);
        }

        return new Uri(await client.GetPreSignedURLAsync(request).ConfigureAwait(false));
    }

    private static async Task<T> GuardAsync<T>(Func<Task<T>> call)
    {
        try
        {
            return await call().ConfigureAwait(false);
        }
        catch (Exception error) when (error is AmazonServiceException or AmazonClientException or HttpRequestException)
        {
            throw new IOException("The object store refused or did not answer.", error);
        }
    }
}
