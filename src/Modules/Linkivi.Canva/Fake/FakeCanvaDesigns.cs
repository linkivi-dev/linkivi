using System.Collections.Concurrent;
using Linkivi.Canva.Contracts;
using Linkivi.Integrations.Contracts;

namespace Linkivi.Canva;

/// <summary>
/// The designs of the fake Canva (« Canva:Source » = « Fake »), without network: those of <see cref="FakeCanvaCatalog"/>. Like Canva, a refresh
/// token is used once and replaced. The tests make it fail with <see cref="Down"/> and <see cref="Lost"/>.
/// </summary>
internal sealed class FakeCanvaDesigns : ICanvaDesignSource
{
    private const string Prefix = "fake-file:";

    /// <summary>Ends the job of a video export.</summary>
    private const string VideoJob = "|video";

    private readonly ConcurrentDictionary<string, bool> spent = new();

    /// <summary>Canva does not answer.</summary>
    public bool Down { get; set; }

    /// <summary>The access was withdrawn: Canva refuses the access tokens and every refresh token.</summary>
    public bool Lost { get; set; }

    /// <summary>Canva refuses to export: the design needs a licence the account has not.</summary>
    public bool RefusesExports { get; set; }

    /// <summary>Canva keeps making the files, until set back to false: the export waits (applications.md, rule 102).</summary>
    public bool Holds { get; set; }

    /// <summary>The designs changed in Canva since the catalogue, and when.</summary>
    private readonly ConcurrentDictionary<string, DateTimeOffset> changed = new();

    /// <summary>The designs whose number of pages changed.</summary>
    private readonly ConcurrentDictionary<string, int> resized = new();

    /// <summary>The designs deleted in Canva.</summary>
    private readonly ConcurrentDictionary<string, bool> deleted = new();

    /// <summary>How many access tokens were given, for the tests.</summary>
    public int Refreshed => spent.Count;

    public Task<CanvaTokens?> RefreshAsync(ProviderCredentials credentials, string refreshToken, CancellationToken cancellationToken)
    {
        Fail(withAccess: false);
        return Task.FromResult(!Lost && refreshToken.StartsWith("fake-refresh-", StringComparison.Ordinal) && spent.TryAdd(refreshToken, true)
            ? new CanvaTokens($"fake-access-{Guid.NewGuid():N}", $"fake-refresh-{Guid.NewGuid():N}", TimeSpan.FromHours(4))
            : null);
    }

    public Task<IReadOnlyList<CanvaDesign>> ListAsync(string access, string? search, CancellationToken cancellationToken)
    {
        Fail();
        var words = search?.Trim() ?? "";
        return Task.FromResult<IReadOnlyList<CanvaDesign>>(
            FakeCanvaCatalog.Designs.Select(d => Now(d.Id)).OfType<CanvaDesign>().Where(d => d.Title.Contains(words, StringComparison.CurrentCultureIgnoreCase)).ToList());
    }

    public Task<CanvaFolderItems?> FolderAsync(string access, string folderId, CancellationToken cancellationToken)
    {
        Fail();
        return Task.FromResult(FakeCanvaCatalog.Folder(folderId) is { } folder
            ? new CanvaFolderItems(folder.Folders, folder.Designs.Select(Now).OfType<CanvaDesign>().ToList())
            : null);
    }

    public Task<string?> FolderNameAsync(string access, string folderId, CancellationToken cancellationToken)
    {
        Fail();
        return Task.FromResult(FakeCanvaCatalog.FolderName(folderId));
    }

    public Task<CanvaDesign?> FindAsync(string access, string designId, CancellationToken cancellationToken)
    {
        Fail();
        return Task.FromResult(Now(designId));
    }

    /// <summary>The job is the design, followed by « |video » for a video export.</summary>
    public Task<string> StartExportAsync(string access, CanvaDesign design, bool video, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(design);
        Fail();
        return Task.FromResult(video ? design.Id + VideoJob : design.Id);
    }

    public Task<CanvaJob> JobAsync(string access, string jobId, CancellationToken cancellationToken)
    {
        Fail();
        var video = jobId.EndsWith(VideoJob, StringComparison.Ordinal);
        if (Holds)
        {
            return Task.FromResult(new CanvaJob(CanvaJobState.Running, []));
        }

        return Task.FromResult(!RefusesExports && Now(video ? jobId[..^VideoJob.Length] : jobId) is { } design
            ? new CanvaJob(CanvaJobState.Done, video ? [$"{Prefix}{design.Id}/0"] : Enumerable.Range(1, design.Pages).Select(p => $"{Prefix}{design.Id}/{p}").ToList())
            : new CanvaJob(CanvaJobState.Failed, [], Refused: true));
    }

    public Task<Stream> DownloadAsync(string address, long maxBytes, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        Fail();
        var (id, page) = address[Prefix.Length..].Split('/') is [var d, var p] ? (d, int.Parse(p, System.Globalization.CultureInfo.InvariantCulture)) : ("", 0);
        return Task.FromResult(page == 0 && id.Length > 0
            ? FakeCanvaCatalog.Video()
            : (Stream)new MemoryStream(FakeCanvaCatalog.Page(id, page, thumbnail: false)));
    }

    /// <summary>A design changed in Canva at <paramref name="at"/>: « Modifié dans Canva » for the contents exported before.</summary>
    public void Change(string designId, DateTimeOffset at) => changed[designId] = at;

    /// <summary>Pages added at the end of a design, or taken out, at <paramref name="at"/>.</summary>
    public void Resize(string designId, int pages, DateTimeOffset at) => (resized[designId], changed[designId]) = (pages, at);

    /// <summary>A design deleted in Canva: « Supprimé dans Canva ».</summary>
    public void Delete(string designId) => deleted[designId] = true;

    /// <summary>The design as Canva gives it now: null once deleted.</summary>
    private CanvaDesign? Now(string designId) =>
        deleted.ContainsKey(designId) ? null
        : FakeCanvaCatalog.Find(designId) is { } design ? design with
        {
            UpdatedAt = changed.TryGetValue(designId, out var at) ? at : design.UpdatedAt,
            Pages = resized.TryGetValue(designId, out var pages) ? pages : design.Pages,
        } : null;

    /// <summary>Canva down, or an access token Canva no longer takes once the access is withdrawn.</summary>
    private void Fail(bool withAccess = true)
    {
        if (Down)
        {
            throw new HttpRequestException("The fake Canva is down.");
        }

        if (withAccess && Lost)
        {
            throw new CanvaAccessException("The fake Canva no longer takes this access token.");
        }
    }
}
