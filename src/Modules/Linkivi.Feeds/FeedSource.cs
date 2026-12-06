namespace Linkivi.Feeds;

/// <summary>What an outgoing call brings back: the bytes, at most the size asked, and their type; null on any failure.</summary>
internal sealed record Download(byte[] Content, string? ContentType);

/// <summary>The outgoing calls of the feeds (ADR 0024): the web, protected, or fixed feeds for the tests (« Feeds:Source »).</summary>
internal interface IFeedSource
{
    /// <summary>The content at this address, when it answers in time with at most <paramref name="maxBytes"/>; null otherwise.</summary>
    Task<Download?> GetAsync(Uri address, int maxBytes, CancellationToken cancellationToken);
}

public sealed class FeedOptions
{
    public const string Section = "Feeds";

    /// <summary>« Web » (the default) or « Fake » for the tests.</summary>
    public string Source { get; set; } = "Web";

    public int TimeoutSeconds { get; set; } = 10;
}
