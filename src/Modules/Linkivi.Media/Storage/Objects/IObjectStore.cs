using Linkivi.Media.Contracts;

namespace Linkivi.Media.Storage.Objects;

/// <summary>A bucket of an object store (ADR 0041). Its failures are <see cref="IOException"/>, like those of the disk.</summary>
internal interface IObjectStore
{
    Task PutAsync(string key, Stream content, string contentType, CancellationToken cancellationToken);

    /// <summary>The file, or null when it does not exist.</summary>
    Task<Stream?> OpenAsync(string key, CancellationToken cancellationToken);

    /// <summary>The size of the file, or null when it does not exist.</summary>
    Task<long?> SizeAsync(string key, CancellationToken cancellationToken);

    Task DeleteAsync(string key, CancellationToken cancellationToken);

    /// <summary>Deletes every file whose key starts with <paramref name="prefix"/>.</summary>
    Task DeleteAllAsync(string prefix, CancellationToken cancellationToken);

    /// <summary>Whether the bucket holds a file of Linkivi (its test files aside).</summary>
    Task<bool> AnyAsync(CancellationToken cancellationToken);

    /// <summary>A signed address of the file, valid <see cref="ObjectStores.LinkLife"/>; the browser keeps what it reads there.</summary>
    Task<Uri> LinkAsync(string key, string contentType, string? downloadName, CancellationToken cancellationToken);
}

/// <summary>Opens a bucket from its keys, and runs what the console asks before keeping them.</summary>
internal interface IObjectStores
{
    IObjectStore Open(ObjectStoreKeys keys);

    Task<ObjectStoreCheck> CheckAsync(ObjectStoreKeys keys, CancellationToken cancellationToken);

    /// <summary>Lets any origin read the files with GET (the signed address is the secret); false when the store refused it.</summary>
    Task<bool> PrepareAsync(ObjectStoreKeys keys, CancellationToken cancellationToken);
}

internal static class ObjectStores
{
    /// <summary>Long enough to download a long video (rule 25).</summary>
    public static readonly TimeSpan LinkLife = TimeSpan.FromHours(1);

    /// <summary>Where « Tester » writes its file; never counted as a media.</summary>
    public const string TestPrefix = "linkivi-test/";

    /// <summary>A media never changes under its key (a retouch makes a new one): the browser keeps it a month.</summary>
    public const string CacheControl = "private, max-age=2592000, immutable";

    public static string ContentDisposition(string downloadName) =>
        new System.Net.Mime.ContentDisposition { FileName = downloadName, DispositionType = "attachment" }.ToString();
}
