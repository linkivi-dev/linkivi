using Linkivi.Integrations.Console;
using Linkivi.Media.Contracts;

namespace Linkivi.Integrations.Storage;

/// <summary>What the window of the object store posts; a blank <see cref="SecretKey"/> keeps the saved one.</summary>
internal sealed record StorageInput(string? Address, string? Region, string? Bucket, string? AccessKey, string? SecretKey)
{
    /// <summary>Never the secret key.</summary>
    public override string ToString() => $"{nameof(StorageInput)} {{ Address = {Address}, Bucket = {Bucket} }}";
}

internal enum StorageVerdict
{
    Plugged,
    Saved,
    Accepted,

    /// <summary>A field is empty: nothing asked to the store.</summary>
    Missing,

    /// <summary>Not an https address (http only for this machine, in development).</summary>
    AddressInvalid,

    Unreachable,
    Refused,
    BucketMissing,
    BucketPublic,
    Failed,
}

internal sealed record StorageResult(StorageVerdict Verdict, bool Versioned = false, string? Message = null);

/// <summary>Where the media are, as the block and the window of Console › Intégrations show it (administration.md, rules 24 to 27).</summary>
public sealed record StorageFacts(
    ProviderState State, string? Address, string? Region, string? Bucket, string? AccessKey, DateTimeOffset? PluggedAt, DateTimeOffset? SecretSavedAt,
    bool BrowsersAllowed, MediaStorageUse Use, IReadOnlyList<ProviderEvent> Events)
{
    public bool IsPlugged => State != ProviderState.NotPlugged;

    /// <summary>The access key with only its first and last 4 characters.</summary>
    public string? MaskedAccessKey => AccessKey is { Length: > 8 } key ? $"{key[..4]}…{key[^4..]}" : AccessKey is null ? null : "…";

    /// <summary>« Débrancher » leaves files nowhere to be read: refused while the store holds media or a move runs (rule 26).</summary>
    public bool CanUnplug => State == ProviderState.Plugged && !Use.StoreHasFiles && Use.Move is not (MediaMoveState.Running or MediaMoveState.Paused);
}
