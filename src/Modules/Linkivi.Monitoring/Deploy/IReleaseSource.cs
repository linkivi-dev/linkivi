namespace Linkivi.Monitoring.Deploy;

public enum ReleaseChecks
{
    Passed,
    Running,
    Failed,
}

public sealed record ReleaseChange(int Number, string Title);

/// <summary>
/// What can be put on the server: the head of the main branch, what it brings since the version in place, and the players of the last
/// version whose tests all passed. <paramref name="IsWhole"/> is false when the version in place is too old for the whole list.
/// </summary>
public sealed record Release(string Commit, ReleaseChecks Checks, IReadOnlyList<ReleaseChange> Changes, bool IsWhole, string? Players)
{
    public string Version => Commit[..7];

    /// <summary>Whether <paramref name="version"/>, the short number of the version in place, is this very one.</summary>
    public bool Is(string version) => version.Length >= 7 && Commit.StartsWith(version, StringComparison.Ordinal);
}

internal interface IReleaseSource
{
    /// <summary>Null when it cannot be read now. <paramref name="fresh"/>: does not trust an answer older than a minute.</summary>
    Task<Release?> ReadAsync(string current, bool fresh, CancellationToken cancellationToken = default);
}

/// <summary>The release a test chooses (Monitoring:Source = Fake).</summary>
internal sealed class FakeReleaseSource : IReleaseSource
{
    public Release? Release { get; set; } = new(
        "5fcfdaf0c1d2e3f4a5b6c7d8e9f0a1b2c3d4e5f6", ReleaseChecks.Passed,
        [new(12, "Lire les vidéos avec le lecteur d'Android"), new(11, "Garder une zone repliée")], true, "1.0.12");

    public Task<Release?> ReadAsync(string current, bool fresh, CancellationToken cancellationToken = default) => Task.FromResult(Release);
}
