using Linkivi.Feeds.Contracts;
using Linkivi.Modularity;

namespace Linkivi.Feeds;

/// <summary>The feeds of the current organization (applications.md, rules 48 to 52; ADR 0024).</summary>
internal sealed class FeedService(FeedCache cache, IFeedSource source, ICurrentOrganization organization, TimeProvider clock) : IFeeds
{
    public const int MaxFeedBytes = 2 * 1024 * 1024;

    public const int MaxImageBytes = 5 * 1024 * 1024;

    /// <summary>A feed is read again at most this often by the screens (rule 51).</summary>
    public static readonly TimeSpan Fresh = TimeSpan.FromMinutes(15);

    /// <summary>« Vérifier » twice within this time gives the same answer, without reading again.</summary>
    public static readonly TimeSpan Checked = TimeSpan.FromMinutes(1);

    private static readonly string[] ImageTypes = ["image/jpeg", "image/png", "image/webp", "image/gif"];

    private Guid Organization => organization.OrganizationId ?? Guid.Empty;

    public async Task<FeedCheck> CheckAsync(string? address, CancellationToken cancellationToken = default)
    {
        if (FeedAddress.Normalize(address) is not { } usable)
        {
            return new FeedCheck(FeedStatus.Invalid);
        }

        var entry = await ReadAsync(usable, Checked, cancellationToken, retryFailure: true).ConfigureAwait(false);
        return entry.LastStatus == FeedStatus.Found ? new FeedCheck(FeedStatus.Found, entry.News) : new FeedCheck(entry.LastStatus ?? FeedStatus.Unreachable);
    }

    public async Task<FeedNews?> LatestAsync(string address, CancellationToken cancellationToken = default)
    {
        if (FeedAddress.Normalize(address) is not { } usable)
        {
            return null;
        }

        var entry = await ReadAsync(usable, Fresh, cancellationToken).ConfigureAwait(false);
        return entry.News is { } news ? news with { FailingSince = entry.FailingSince } : null;
    }

    public async Task<FeedImage?> ImageAsync(string address, string image, CancellationToken cancellationToken = default)
    {
        if (FeedAddress.Normalize(address) is not { } usable || cache.Find(Organization, usable) is not { } entry || !entry.Images.TryGetValue(image, out var uri))
        {
            return null;
        }

        var download = await source.GetAsync(uri, MaxImageBytes, cancellationToken).ConfigureAwait(false);
        var type = download?.ContentType?.ToLowerInvariant();
        return download is not null && ImageTypes.Contains(type) ? new FeedImage(download.Content, type!) : null;
    }

    public IReadOnlyDictionary<string, DateTimeOffset> Failing(IEnumerable<string> addresses) =>
        addresses.Distinct(StringComparer.Ordinal)
            .Select(a => (Address: a, Entry: FeedAddress.Normalize(a) is { } usable ? cache.Find(Organization, usable) : null))
            .Where(a => a.Entry?.FailingSince is not null)
            .ToDictionary(a => a.Address, a => a.Entry!.FailingSince!.Value, StringComparer.Ordinal);

    /// <summary>
    /// The entry of the feed, read again when its last attempt is older than <paramref name="age"/>, or failed and <paramref name="retryFailure"/>
    /// (« Réessayer »); one read at a time per feed. A read cancelled by the caller leaves the entry as it was.
    /// </summary>
    private async Task<FeedEntry> ReadAsync(string address, TimeSpan age, CancellationToken cancellationToken, bool retryFailure = false)
    {
        var entry = cache.Entry(Organization, address, clock.GetUtcNow());
        if (IsRecent(entry, age) && !(retryFailure && entry.LastStatus != FeedStatus.Found))
        {
            return entry;
        }

        await entry.Reading.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (IsRecent(entry, age) && !(retryFailure && entry.LastStatus != FeedStatus.Found))
            {
                return entry;
            }

            var uri = new Uri(address);
            var download = await source.GetAsync(uri, MaxFeedBytes, cancellationToken).ConfigureAwait(false);
            var parsed = download is null ? null : FeedParser.Parse(download.Content, uri);
            var now = clock.GetUtcNow();
            entry.AttemptedAt = now;
            entry.LastStatus = download is null ? FeedStatus.Unreachable : parsed is null ? FeedStatus.NotAFeed : FeedStatus.Found;
            if (parsed is null)
            {
                entry.FailingSince ??= now;
                return entry;
            }

            var images = new Dictionary<string, Uri>(StringComparer.Ordinal);
            var articles = parsed.Articles.Select(a =>
            {
                var key = a.Image is { } image ? FeedAddress.KeyOf(image.AbsoluteUri)[..16] : null;
                if (key is not null)
                {
                    images[key] = a.Image!;
                }

                return new FeedArticle(a.Title, a.Summary, a.PublishedAt, a.Link, key);
            }).ToList();
            entry.News = new FeedNews(parsed.Title, articles, now);
            entry.Images = images;
            entry.FailingSince = null;
            return entry;
        }
        finally
        {
            entry.Reading.Release();
        }
    }

    private bool IsRecent(FeedEntry entry, TimeSpan age) => entry.AttemptedAt is { } at && clock.GetUtcNow() - at < age;
}
