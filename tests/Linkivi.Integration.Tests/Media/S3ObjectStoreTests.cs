using Amazon.Runtime;
using Amazon.S3;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Linkivi.Media.Contracts;
using Linkivi.Media.Storage.Objects;

namespace Linkivi.Integration.Tests.Media;

/// <summary>
/// The real S3 client against a real store compatible with S3 (RustFS, in a container): what « Tester » proves, and what Linkivi does
/// with the files (ADR 0041). Infomaniak itself is checked by hand (verifications-reelles.md).
/// </summary>
public sealed class S3ObjectStoreTests : IAsyncLifetime
{
    private const string Access = "linkivi-access";
    private const string Secret = "linkivi-secret-2026";

    private readonly IContainer store = new ContainerBuilder("rustfs/rustfs:1.1.0")
        .WithEnvironment("RUSTFS_ACCESS_KEY", Access).WithEnvironment("RUSTFS_SECRET_KEY", Secret)
        .WithPortBinding(9000, true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(9000).ForPath("/health").ForStatusCodeMatching(_ => true)))
        .Build();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string Address => $"http://localhost:{store.GetMappedPublicPort(9000)}/";

    public async ValueTask InitializeAsync()
    {
        await store.StartAsync(Token);
        using var client = new AmazonS3Client(new BasicAWSCredentials(Access, Secret), new AmazonS3Config { ServiceURL = Address, ForcePathStyle = true, AuthenticationRegion = "us-east-1" });
        await client.PutBucketAsync("linkivi-medias", Token);
    }

    public async ValueTask DisposeAsync() => await store.DisposeAsync();

    [Fact]
    public async Task Tester_proves_the_bucket_and_says_what_is_wrong()
    {
        var stores = new S3ObjectStores(new OneClient(), TimeProvider.System);

        var accepted = await stores.CheckAsync(new ObjectStoreKeys(Address, "us-east-1", "linkivi-medias", Access, Secret), Token);
        var refused = await stores.CheckAsync(new ObjectStoreKeys(Address, "us-east-1", "linkivi-medias", Access, "wrong-secret"), Token);
        var missing = await stores.CheckAsync(new ObjectStoreKeys(Address, "us-east-1", "nowhere", Access, Secret), Token);
        var down = await stores.CheckAsync(new ObjectStoreKeys("http://localhost:1/", "us-east-1", "linkivi-medias", Access, Secret), Token);

        Assert.Equal(ObjectStoreVerdict.Accepted, accepted.Verdict);
        Assert.Equal(ObjectStoreVerdict.Refused, refused.Verdict);
        Assert.Equal(ObjectStoreVerdict.BucketMissing, missing.Verdict);
        Assert.Equal(ObjectStoreVerdict.Unreachable, down.Verdict);
        Assert.False(await stores.OpenAsAny(Address, Access, Secret));
    }

    [Fact]
    public async Task A_file_is_written_read_through_a_signed_link_and_deleted_with_its_organization()
    {
        var stores = new S3ObjectStores(new OneClient(), TimeProvider.System);
        var bucket = stores.Open(new ObjectStoreKeys(Address, "us-east-1", "linkivi-medias", Access, Secret));
        var organization = Guid.NewGuid().ToString("N");
        byte[] picture = [0x89, (byte)'P', (byte)'N', (byte)'G', 1, 2, 3];

        await bucket.PutAsync($"{organization}/a.png", new MemoryStream(picture), "image/png", Token);
        var size = await bucket.SizeAsync($"{organization}/a.png", Token);
        await using var read = await bucket.OpenAsync($"{organization}/a.png", Token);
        using var copy = new MemoryStream();
        await read!.CopyToAsync(copy, Token);
        var link = await bucket.LinkAsync($"{organization}/a.png", "image/png", "Façade.png", Token);
        using var http = new HttpClient();
        using var linked = await http.GetAsync(link, Token);
        var any = await bucket.AnyAsync(Token);
        await bucket.DeleteAllAsync($"{organization}/", Token);

        Assert.Equal(picture.Length, size);
        Assert.Equal(picture, copy.ToArray());
        Assert.Contains("X-Amz-Signature=", link.Query, StringComparison.Ordinal);
        Assert.Equal(System.Net.HttpStatusCode.OK, linked.StatusCode);
        Assert.Equal(picture, await linked.Content.ReadAsByteArrayAsync(Token));
        Assert.Equal("image/png", linked.Content.Headers.ContentType?.MediaType);
        Assert.Contains("attachment", linked.Content.Headers.ContentDisposition?.ToString(), StringComparison.Ordinal);
        Assert.True(any);
        Assert.Null(await bucket.SizeAsync($"{organization}/a.png", Token));
        Assert.Null(await bucket.OpenAsync($"{organization}/missing.png", Token));
        Assert.False(await bucket.AnyAsync(Token));
    }

    private sealed class OneClient : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }
}

internal static class StoresSteps
{
    /// <summary>Whether a fresh bucket holds any file of Linkivi: « Tester » leaves none behind.</summary>
    public static Task<bool> OpenAsAny(this S3ObjectStores stores, string address, string access, string secret) =>
        stores.Open(new ObjectStoreKeys(address, "us-east-1", "linkivi-medias", access, secret)).AnyAsync(TestContext.Current.CancellationToken);
}
