namespace Linkivi.Screens.Widgets;

/// <summary>A refused widget, as the window of a screen or of a scene explains it.</summary>
internal static class WidgetOutcomes
{
    public static ScreenOutcome Of(WidgetOutcome outcome) => outcome switch
    {
        WidgetOutcome.TextMissing => ScreenOutcome.WidgetTextMissing,
        WidgetOutcome.TextTooLong => ScreenOutcome.WidgetTextTooLong,
        WidgetOutcome.LabelTooLong => ScreenOutcome.WidgetLabelTooLong,
        WidgetOutcome.PlaceTaken => ScreenOutcome.WidgetPlaceTaken,
        WidgetOutcome.NoRoom => ScreenOutcome.WidgetNoRoom,
        WidgetOutcome.AddressInvalid => ScreenOutcome.WidgetAddressInvalid,
        WidgetOutcome.NotAFeed => ScreenOutcome.WidgetNotAFeed,
        WidgetOutcome.CountInvalid => ScreenOutcome.WidgetCountInvalid,
        WidgetOutcome.PlaceMissing => ScreenOutcome.WidgetPlaceMissing,
        WidgetOutcome.LinkInvalid => ScreenOutcome.WidgetLinkInvalid,
        WidgetOutcome.DateMissing => ScreenOutcome.WidgetDateMissing,
        _ => ScreenOutcome.WidgetRefused,
    };
}
