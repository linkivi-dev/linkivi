namespace Linkivi.Media.Contracts;

/// <summary>
/// An object store compatible with S3 (administration.md, rule 24; ADR 0041): its address, its region, the bucket and the keys of access.
/// </summary>
public sealed record ObjectStoreKeys(string Address, string Region, string Bucket, string AccessKey, string SecretKey)
{
    /// <summary>Never the secret key.</summary>
    public override string ToString() => $"{nameof(ObjectStoreKeys)} {{ Address = {Address}, Bucket = {Bucket} }}";
}

public enum ObjectStoreVerdict
{
    Accepted,

    /// <summary>No answer from the address.</summary>
    Unreachable,

    /// <summary>The store refused the keys.</summary>
    Refused,

    /// <summary>No bucket of this name with these keys.</summary>
    BucketMissing,

    /// <summary>Anyone may read the bucket: refused (rule 24).</summary>
    BucketPublic,

    /// <summary>The bucket answers but a test file could not be written, read back, deleted, or read through a signed link.</summary>
    Failed,
}

/// <summary>What « Tester » found; <see cref="Message"/> is the store's own code of error, never its whole answer.</summary>
public sealed record ObjectStoreCheck(ObjectStoreVerdict Verdict, bool Versioned = false, string? Message = null);

public enum MediaMoveState
{
    /// <summary>Never asked, or nothing on the disk to move.</summary>
    None,
    Running,
    Paused,
    Done,
}

/// <summary>
/// Where the media are: the files left on the server's disk, and the move to the object store (counts since the move began).
/// <see cref="StoreHasFiles"/> blocks « Débrancher ».
/// </summary>
public sealed record MediaStorageUse(int DiskFiles, long DiskBytes, MediaMoveState Move, int Moved, int ToMove, long MovedBytes, long BytesToMove, bool StoreHasFiles);

/// <summary>What Console › Intégrations asks of the storage of the media (administration.md, rules 24 to 27).</summary>
public interface IMediaStorageConsole
{
    /// <summary>« Tester »: the bucket exists and is private; a test file is written, read, read through a signed link, then deleted.</summary>
    Task<ObjectStoreCheck> TestAsync(ObjectStoreKeys keys, CancellationToken cancellationToken = default);

    /// <summary>« Enregistrer »: lets browsers and screens read the files through signed links (CORS); false when the store refused it.</summary>
    Task<bool> PrepareAsync(ObjectStoreKeys keys, CancellationToken cancellationToken = default);

    /// <summary>The keys changed in the console: the next file goes where they now say.</summary>
    void Reload();

    Task<MediaStorageUse> UseAsync(CancellationToken cancellationToken = default);

    /// <summary>« Déplacer vers le stockage objet », or resumes a paused move; nothing without an object store.</summary>
    Task StartMoveAsync(CancellationToken cancellationToken = default);

    Task PauseMoveAsync(CancellationToken cancellationToken = default);
}
