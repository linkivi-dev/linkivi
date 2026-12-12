using Linkivi.Feeds.Contracts;
using Linkivi.Screens.Player;

namespace Linkivi.Screens.Widgets;

public enum WidgetOutcome
{
    Done,
    NotFound,
    TextMissing,
    TextTooLong,
    LabelTooLong,
    PlaceRefused,
    PlaceTaken,
    NoRoom,
    AddressInvalid,
    NotAFeed,
    CountInvalid,

    /// <summary>A weather widget without a place (rule 65).</summary>
    PlaceMissing,

    /// <summary>A QR code without a link it can open (rule 80).</summary>
    LinkInvalid,

    /// <summary>A countdown without its date and time (rule 81).</summary>
    DateMissing,
}

/// <summary>A line of Réglages > Widgets (applications.md, rule 19): the kind, whether it is on, and the screens it is on.</summary>
public sealed record WidgetRow(WidgetKind Kind, bool Enabled, IReadOnlyList<string> Screens);

public sealed record WidgetListing(IReadOnlyList<WidgetRow> Rows, int ScreenCount, bool CanManage);

/// <summary>
/// A widget in the window of a screen (ecrans.md, rule 49), and what that window posts for it: on or off on this screen, and its
/// settings there, the defaults when it was never added (applications.md, rules 23 to 28).
/// </summary>
public sealed record ScreenWidget(WidgetKind Kind, bool On, WidgetPlace Place, WidgetSize Size, WidgetLook Look, WidgetSettings Settings)
{
    public PlayerWidget Player => WidgetRules.ToPlayer(Kind, Place, Size, Look, Settings);
}

/// <summary>A screen a widget can be copied to (applications.md, rule 29); <paramref name="Has"/> when the widget is on there already.</summary>
public sealed record CopyTarget(Guid Id, string Name, string Zone, bool Has);

/// <summary>How many screens got the widget, and those left aside because its place is taken there.</summary>
public sealed record CopyResult(WidgetOutcome Outcome, int Copied, IReadOnlyList<string> Skipped);

/// <summary>The rules a widget of a screen is checked against before it is kept (applications.md, rules 23 to 27).</summary>
internal static class WidgetChecks
{
    public static WidgetOutcome? Check(ScreenWidget widget)
    {
        if (!widget.On)
        {
            return null;
        }

        var text = widget.Settings.Text.Trim();
        return widget.Kind == WidgetKind.Weather && widget.Settings.WeatherPlace is null ? WidgetOutcome.PlaceMissing
            : widget.Kind == WidgetKind.Rss && FeedAddress.Normalize(widget.Settings.Address) is null ? WidgetOutcome.AddressInvalid
            : widget.Kind == WidgetKind.Rss && widget.Settings.Count is < 1 or > WidgetSettings.MaxTitles ? WidgetOutcome.CountInvalid
            : widget.Kind == WidgetKind.QrCode && !WidgetSettings.IsLink(widget.Settings.Address.Trim()) ? WidgetOutcome.LinkInvalid
            : widget.Kind == WidgetKind.QrCode && text.Length > WidgetSettings.QrTextMaxLength ? WidgetOutcome.TextTooLong
            : widget.Kind == WidgetKind.Countdown && widget.Settings.Moment is null ? WidgetOutcome.DateMissing
            : widget.Kind == WidgetKind.Countdown && (text.Length > WidgetSettings.TitleMaxLength || widget.Settings.Done.Trim().Length > WidgetSettings.DoneMaxLength) ? WidgetOutcome.TextTooLong
            : widget.Kind is WidgetKind.Ticker or WidgetKind.Message && text.Length == 0 ? WidgetOutcome.TextMissing
            : widget.Kind == WidgetKind.Ticker && text.Length > WidgetSettings.TickerMaxLength ? WidgetOutcome.TextTooLong
            : widget.Kind == WidgetKind.Message && text.Length > WidgetSettings.MessageMaxLength ? WidgetOutcome.TextTooLong
            : widget.Kind is WidgetKind.Ticker or WidgetKind.Rss or WidgetKind.Weather && widget.Settings.Label.Trim().Length > WidgetSettings.LabelMaxLength ? WidgetOutcome.LabelTooLong
            : !Enum.IsDefined(widget.Place) || !WidgetRules.Fits(widget.Kind, widget.Place) ? WidgetOutcome.PlaceRefused
            : !Enum.IsDefined(widget.Size) || !Enum.IsDefined(widget.Look) ? WidgetOutcome.PlaceRefused
            : null;
    }

    /// <summary>Only what the kind uses, trimmed; an unknown choice falls back to the default.</summary>
    public static WidgetSettings Kept(WidgetKind kind, WidgetSettings posted)
    {
        var standard = new WidgetSettings();
        return kind switch
        {
            WidgetKind.Clock => standard with
            {
                Face = WidgetSettings.Faces.Contains(posted.Face) ? posted.Face : standard.Face,
                Date = WidgetSettings.Dates.Contains(posted.Date) ? posted.Date : standard.Date,
                Hour24 = posted.Hour24,
                Align = Aligned(posted.Align),
            },
            WidgetKind.Ticker => standard with
            {
                Text = Lines(posted.Text),
                Label = posted.Label.Trim(),
                Speed = WidgetSettings.Speeds.Contains(posted.Speed) ? posted.Speed : standard.Speed,
            },
            WidgetKind.Rss => standard with
            {
                Address = FeedAddress.Normalize(posted.Address) ?? posted.Address.Trim(),
                Label = posted.Label.Trim(),
                Count = posted.Count,
                Separator = WidgetSettings.Separators.Contains(posted.Separator) ? posted.Separator : standard.Separator,
                Time = posted.Time,
                Speed = WidgetSettings.Speeds.Contains(posted.Speed) ? posted.Speed : standard.Speed,
            },
            WidgetKind.Weather => standard with
            {
                Location = posted.Location.Trim(),
                Region = posted.Region.Trim(),
                Latitude = posted.Latitude is { } latitude ? Math.Round(latitude, 4) : null,
                Longitude = posted.Longitude is { } longitude ? Math.Round(longitude, 4) : null,
                Label = posted.Label.Trim(),
                Show = WidgetSettings.Shows.Contains(posted.Show) ? posted.Show : standard.Show,
                MinMax = posted.MinMax,
                Wind = posted.Wind,
                Unit = WidgetSettings.Units.Contains(posted.Unit) ? posted.Unit : standard.Unit,
                Align = Aligned(posted.Align),
            },
            WidgetKind.QrCode => standard with { Address = posted.Address.Trim(), Text = posted.Text.Trim() },
            WidgetKind.Countdown => standard with
            {
                Text = posted.Text.Trim(),
                At = posted.At.Trim(),
                Display = WidgetSettings.Displays.Contains(posted.Display) ? posted.Display : standard.Display,
                After = WidgetSettings.Afters.Contains(posted.After) ? posted.After : standard.After,
                Done = posted.Done.Trim(),
                Align = Aligned(posted.Align),
            },
            _ => standard with { Text = posted.Text.Trim(), Align = Aligned(posted.Align) },
        };
    }

    private static string Aligned(string align) => WidgetSettings.Aligns.Contains(align) ? align : new WidgetSettings().Align;

    private static string Lines(string text) => string.Join('\n', text.Trim().Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Select(l => l.Trim()));
}
