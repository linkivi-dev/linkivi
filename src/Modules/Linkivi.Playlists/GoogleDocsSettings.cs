using System.Text.Json.Serialization;
using Linkivi.Google.Contracts;
using Linkivi.Playlists.Contracts;

namespace Linkivi.Playlists;

/// <summary>
/// The settings of a Google Docs content, kept as JSON in the content (applications.md, rules 129 to 129 quater; ADR 0045): the document, the
/// copy whose pages it shows, and how they are shown.
/// </summary>
public sealed record GoogleDocsSettings : GooglePagesSettings
{
    /// <summary>The page as wide as the screen, moving up from the start to the end of the document, once.</summary>
    public const string Scroll = "scroll";

    /// <summary>Two whole pages at once: side by side, or one above the other on a portrait screen.</summary>
    public const string Two = "two";

    /// <summary>One whole page at once.</summary>
    public const string One = "one";

    public const string Slow = "slow";

    public const string Normal = "normal";

    public const string Fast = "fast";

    public const string Dark = "dark";

    public const string Light = "light";

    public const string Color = "color";

    public const int DefaultSeconds = 20;

    /// <summary>How long a scrolling document stays still, at its start and at its end together.</summary>
    private const int Still = 6;

    private const int ShortestScroll = 10;

    /// <summary>The paper left around the text once the margins are cut, in shares of the width of the page.</summary>
    private const double Padding = 0.03;

    /// <summary>The height of an A4 page for a width of 1: the speeds are counted for such a page.</summary>
    private const double A4 = 1.4142;

    public string Layout { get; init; } = Scroll;

    public string Speed { get; init; } = Normal;

    /// <summary>« Couper les marges blanches »: the text gets larger, the document is left as it is.</summary>
    public bool Trim { get; init; } = true;

    /// <summary>« Fond autour des pages ».</summary>
    public string Surround { get; init; } = Dark;

    /// <summary>The shape of each page, beside <see cref="PagesSettings.Pages"/>.</summary>
    public IReadOnlyList<PageShape> Shapes { get; init; } = [];

    /// <summary>The background, as the player gets it.</summary>
    [JsonIgnore]
    public string SurroundColor => Surround switch { Light => "#EEF2F6", Color => "#1F5A8F", _ => "#0B1420" };

    /// <summary>A blank page is left out with the margins, unless the document has nothing else.</summary>
    public override bool Passes(int number) => !Trim || number > Shapes.Count || !Shapes[number - 1].Blank || Shapes.All(s => s.Blank);

    /// <summary>How many times the screen changes: one page or two at a time.</summary>
    [JsonIgnore]
    public int Views => Layout == Two ? (Math.Max(1, PlayedCount) + 1) / 2 : Layout == One ? Math.Max(1, PlayedCount) : 1;

    [JsonIgnore]
    public override int TotalSeconds => Layout == Scroll ? ScrollSeconds : Views * SecondsPerPage;

    /// <summary>Its pages, only counted once they are there, last more than 60 minutes: it stays out of the screens (rule 129 quater).</summary>
    [JsonIgnore]
    public bool TooLong => Pages.Count > 0 && TotalSeconds > Applications.MaxSeconds;

    /// <summary>The pages that pass, each with the part of it that is shown.</summary>
    [JsonIgnore]
    public IReadOnlyList<DocumentPage> Shown
    {
        get
        {
            var played = Pages.Select((media, i) => (Media: media, Number: i + 1, Shape: i < Shapes.Count ? Shapes[i] : new PageShape(A4, 0, 0, 1, 1)))
                .Where(p => Passes(p.Number)).ToList();
            var written = played.Select(p => p.Shape).Where(s => !s.Blank).ToList();
            if (!Trim || written.Count == 0)
            {
                return played.Select(p => new DocumentPage(p.Media, p.Shape.Ratio, 0, 0, 1, 1)).ToList();
            }

            // The same sides for every page, so that the text keeps its size; the same top and bottom too when whole pages are shown.
            var (left, right) = (Math.Max(0, written.Min(s => s.Left) - Padding), Math.Min(1, written.Max(s => s.Right) + Padding));
            var (top, bottom) = (written.Min(s => s.Top), written.Max(s => s.Bottom));
            return played.Select(p =>
            {
                var (from, to) = Layout == Scroll ? (p.Shape.Top, p.Shape.Bottom) : (top, bottom);
                var around = Padding / p.Shape.Ratio;
                return new DocumentPage(p.Media, p.Shape.Ratio, Round(left), Round(Math.Max(0, from - around)), Round(right), Round(Math.Min(1, to + around)));
            }).ToList();
        }
    }

    public DocumentShow AsShow() => new(Shown, Layout, SecondsPerPage, SurroundColor);

    /// <summary>The time follows how much is written: a last page half empty takes half the time.</summary>
    private int ScrollSeconds
    {
        get
        {
            var each = Speed switch { Slow => 36, Fast => 15, _ => 23 };
            var pages = Pages.Count == 0 ? Count : Shown.Sum(p => p.Ratio * (p.Bottom - p.Top)) / A4;
            return Math.Max(ShortestScroll, (int)Math.Round(Still + (each * pages)));
        }
    }

    private static double Round(double share) => Math.Round(share, 4);
}
