using Linkivi.Playlists.HtmlPages;
using Linkivi.Ui;

namespace Linkivi.Playlists.Pages;

/// <summary>What the window of a Page HTML content shows in its fields: the saved settings, or what was posted when one was refused (<see cref="HtmlPageForm"/>).</summary>
public sealed record HtmlPageValues(string Name, string Duration, string Transition, string TransitionSpeed, bool Reload, bool Period, string From, string To)
{
    public static HtmlPageValues Of(ContentView content) => content.HtmlPage is not { } page
        ? throw new ArgumentException("Not a Page HTML content.", nameof(content))
        : new(
            content.Name,
            DurationText.Format(content.DurationSeconds),
            page.Transition,
            page.TransitionSpeed,
            page.Reload,
            page.From is not null || page.To is not null,
            page.From is { } from ? ContentForm.DateText(from) : "",
            page.To is { } to ? ContentForm.DateText(to) : "");

    public static HtmlPageValues Posted(Func<string, string?> field) => new(
        field("Name") ?? "",
        field("Duration") ?? "",
        field("Transition") ?? SlideshowSettings.Fade,
        SlideshowSettings.SpeedOf(field("TransitionSpeed")),
        field("Reload") is "on" or "true",
        field("Period") is "on" or "true",
        field("From") ?? "",
        field("To") ?? "");
}
