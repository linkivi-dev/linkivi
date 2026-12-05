namespace Linkivi.Feeds.Contracts;

/// <summary>
/// The RSS and Atom feeds the organization's contents, widgets and compositions read (applications.md, rules 46 to 57; ADR 0024).
/// Every read goes through the protected outgoing calls of this module; a feed is read again at most every 15 minutes.
/// </summary>
public interface IFeeds
{
    /// <summary>Reads the feed now, unless it was read less than a minute ago: « Vérifier » in the back-office (rule 48).</summary>
    Task<FeedCheck> CheckAsync(string? address, CancellationToken cancellationToken = default);

    /// <summary>
    /// The latest articles, read again when the kept ones are 15 minutes old (rule 51); while the feed fails, the last articles
    /// it gave. Null when the address is not usable or the feed never gave anything.
    /// </summary>
    Task<FeedNews?> LatestAsync(string address, CancellationToken cancellationToken = default);

    /// <summary>The image of an article of the feed's kept articles, by its <see cref="FeedArticle.Image"/> number; null otherwise.</summary>
    Task<FeedImage?> ImageAsync(string address, int image, CancellationToken cancellationToken = default);

    /// <summary>Since when each of these feeds fails, for those that failed at their last read (rule 52); nothing is read.</summary>
    IReadOnlyDictionary<string, DateTimeOffset> Failing(IEnumerable<string> addresses);
}
