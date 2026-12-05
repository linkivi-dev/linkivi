using System.Collections.Concurrent;
using Linkivi.Feeds.Contracts;

namespace Linkivi.Feeds;

/// <summary>
/// The feeds read, in the server's memory, per organization and address (ADR 0024): the last articles and the addresses of their
/// images, the last attempt, and since when the feed fails. A restart empties it.
/// </summary>
internal sealed class FeedCache
{
    /// <summary>Beyond this, the feeds the longest unused are forgotten.</summary>
    public const int MaxFeeds = 5000;

    private readonly ConcurrentDictionary<(Guid Organization, string Address), FeedEntry> entries = new();

    public FeedEntry Entry(Guid organization, string address, DateTimeOffset now)
    {
        var entry = entries.GetOrAdd((organization, address), _ => new FeedEntry());
        entry.UsedAt = now;
        if (entries.Count > MaxFeeds)
        {
            foreach (var old in entries.OrderBy(e => e.Value.UsedAt).Take(entries.Count - MaxFeeds).ToList())
            {
                entries.TryRemove(old.Key, out _);
            }
        }

        return entry;
    }

    public FeedEntry? Find(Guid organization, string address) => entries.GetValueOrDefault((organization, address));
}

internal sealed class FeedEntry
{
    public SemaphoreSlim Reading { get; } = new(1, 1);

    public DateTimeOffset UsedAt { get; set; }

    public DateTimeOffset? AttemptedAt { get; set; }

    public FeedStatus? LastStatus { get; set; }

    /// <summary>The last articles the feed gave, kept while it fails (rule 52).</summary>
    public FeedNews? News { get; set; }

    /// <summary>The address of each image of the articles, by its key.</summary>
    public IReadOnlyDictionary<string, Uri> Images { get; set; } = new Dictionary<string, Uri>();

    public DateTimeOffset? FailingSince { get; set; }
}
