namespace Linkivi.Playlists;

/// <summary>
/// The settings of a Flux RSS content, kept as JSON in the content (applications.md, rules 46 to 57). A setting missing from the JSON
/// reads as its default.
/// </summary>
public sealed record RssSettings
{
    public const string Article = "article";
    public const string List = "list";
    public const string Cover = "cover";
    public const string Dark = "dark";
    public const string Light = "light";
    public const string Color = "color";
    public const int MinArticles = 1;
    public const int MaxArticles = 20;

    /// <summary>The address of the feed, checked (rule 48).</summary>
    public string Address { get; init; } = "";

    /// <summary>The title of the feed when it was last checked: the name in the list when none is given.</summary>
    public string? FeedTitle { get; init; }

    /// <summary>The name in the list (rule 53).</summary>
    public string? Name { get; init; }

    /// <summary><see cref="Article"/>, <see cref="List"/> or <see cref="Cover"/> (decision 4).</summary>
    public string Presentation { get; init; } = Article;

    public int Articles { get; init; } = 5;

    public int SecondsPerArticle { get; init; } = 10;

    public bool ShowImage { get; init; } = true;

    public bool ShowSummary { get; init; } = true;

    public bool ShowDate { get; init; } = true;

    public bool ShowSource { get; init; } = true;

    /// <summary>A QR code to the article (decision 8).</summary>
    public bool Qr { get; init; }

    /// <summary><see cref="Dark"/>, <see cref="Light"/> or <see cref="Color"/>, as the widgets.</summary>
    public string Look { get; init; } = Dark;

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    /// <summary>The number of articles times the duration of each (rule 54).</summary>
    public int TotalSeconds => Articles * SecondsPerArticle;

    public string NameShown => Name ?? FeedTitle ?? Address;
}
