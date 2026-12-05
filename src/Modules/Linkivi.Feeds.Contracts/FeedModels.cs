namespace Linkivi.Feeds.Contracts;

/// <summary>What « Vérifier » found (applications.md, rule 48).</summary>
public enum FeedStatus
{
    /// <summary>A feed was read: <see cref="FeedCheck.News"/> holds it, maybe without articles.</summary>
    Found,

    /// <summary>The address is empty or not an http(s) address.</summary>
    Invalid,

    /// <summary>Something answered, but not a feed.</summary>
    NotAFeed,

    /// <summary>No answer, an error, too big, too slow, or a private address.</summary>
    Unreachable,
}

public sealed record FeedCheck(FeedStatus Status, FeedNews? News = null);

/// <summary>
/// A feed as read: its <paramref name="Title"/> (the source of its articles), the articles from the most recent,
/// when it was <paramref name="ReadAt"/> last time it answered, and since when it fails, if it does.
/// </summary>
public sealed record FeedNews(string Title, IReadOnlyList<FeedArticle> Articles, DateTimeOffset ReadAt, DateTimeOffset? FailingSince = null)
{
    /// <summary>The date of the most recent article, otherwise when the feed was read (« mis à jour il y a 8 min »).</summary>
    public DateTimeOffset UpdatedAt => Articles.Select(a => a.PublishedAt).OfType<DateTimeOffset>().DefaultIfEmpty(ReadAt).Max();
}

/// <summary>
/// An article (rule 50): its title, its summary as plain text (300 characters at most), its date, its link, and the key of its
/// image (<see cref="IFeeds.ImageAsync"/>), the same as long as the image's address is, null without image.
/// </summary>
public sealed record FeedArticle(string Title, string Summary, DateTimeOffset? PublishedAt, string? Link, string? Image);

/// <summary>An image of an article, read through the protected outgoing calls.</summary>
public sealed record FeedImage(byte[] Content, string ContentType);
