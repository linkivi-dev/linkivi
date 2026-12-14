using System.Collections.Concurrent;

namespace Linkivi.Canva;

/// <summary>
/// How far the download of each export's files from Canva went, in percent, while it runs (applications.md, rule 102): kept in memory only,
/// for the window « Préparation »; a restart forgets it and the window shows the step without a percentage.
/// </summary>
internal sealed class CanvaProgress
{
    private readonly ConcurrentDictionary<Guid, int> downloaded = new();

    public void Downloaded(Guid exportId, double share) => downloaded[exportId] = (int)Math.Clamp(Math.Floor(share * 100), 0, 100);

    public int? DownloadedOf(Guid exportId) => downloaded.TryGetValue(exportId, out var percent) ? percent : null;

    public void Forget(Guid exportId) => downloaded.TryRemove(exportId, out _);
}
