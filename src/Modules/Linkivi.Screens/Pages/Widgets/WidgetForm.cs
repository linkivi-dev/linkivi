using Linkivi.Screens.Widgets;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Screens.Pages.Widgets;

/// <summary>What the Widgets tab of the window of a screen or of a scene posted (applications.md, rules 23 to 28; scenes.md, rule 9).</summary>
internal static class WidgetForm
{
    /// <summary>One widget per kind the tab showed; a missing choice keeps what the screen or scene has. Null when the tab showed no widget.</summary>
    public static List<ScreenWidget>? Posted(HttpRequest? request, IReadOnlyList<ScreenWidget> had)
    {
        if (request?.HasFormContentType != true || request.Form["Input.W.Shown"] is not { Count: > 0 } shown)
        {
            return null;
        }

        string? Form(string key) => request.Form.TryGetValue(key, out var value) ? value.ToString() : null;
        var posted = new List<ScreenWidget>();
        foreach (var kind in shown.Select(Kind).OfType<WidgetKind>().Distinct())
        {
            var old = had.FirstOrDefault(w => w.Kind == kind) ?? WidgetRules.Default(kind);
            string Value(string name) => Form($"Input.W.{kind}.{name}") ?? "";
            var settings = new WidgetSettings(
                Value("Face") is { Length: > 0 } face ? face : old.Settings.Face,
                Value("Date") is { Length: > 0 } date ? date : old.Settings.Date,
                Value("Hour24") is { Length: > 0 } hour ? hour == "true" : old.Settings.Hour24,
                Form($"Input.W.{kind}.Text") ?? old.Settings.Text,
                Form($"Input.W.{kind}.Label") ?? old.Settings.Label,
                Value("Speed") is { Length: > 0 } speed ? speed : old.Settings.Speed,
                Value("Align") is { Length: > 0 } align ? align : old.Settings.Align,
                Form($"Input.W.{kind}.Address") ?? old.Settings.Address,
                Value("Count") is { Length: > 0 } count ? int.TryParse(count, out var n) ? n : 0 : old.Settings.Count,
                Value("Separator") is { Length: > 0 } separator ? separator : old.Settings.Separator,
                Value("Time") is { Length: > 0 } time ? time == "true" : old.Settings.Time,
                Form($"Input.W.{kind}.Location") ?? old.Settings.Location,
                Form($"Input.W.{kind}.Region") ?? old.Settings.Region,
                Value("Latitude") is { Length: > 0 } latitude ? Degrees(latitude) : old.Settings.Latitude,
                Value("Longitude") is { Length: > 0 } longitude ? Degrees(longitude) : old.Settings.Longitude,
                Value("Show") is { Length: > 0 } show ? show : old.Settings.Show,
                Value("MinMax") is { Length: > 0 } minMax ? minMax == "true" : old.Settings.MinMax,
                Value("Wind") is { Length: > 0 } wind ? wind == "true" : old.Settings.Wind,
                Value("Unit") is { Length: > 0 } unit ? unit : old.Settings.Unit,
                Form($"Input.W.{kind}.At") ?? old.Settings.At,
                Value("Display") is { Length: > 0 } display ? display : old.Settings.Display,
                Value("After") is { Length: > 0 } after ? after : old.Settings.After,
                Form($"Input.W.{kind}.Done") ?? old.Settings.Done);
            posted.Add(new ScreenWidget(
                kind, Value("On") == "true", Named<WidgetPlace>(Form($"Input.W.{kind}.Place")) ?? old.Place, Named<WidgetSize>(Form($"Input.W.{kind}.Size")) ?? old.Size,
                Named<WidgetLook>(Form($"Input.W.{kind}.Look")) ?? old.Look, settings));
        }

        return posted;
    }

    public static WidgetKind? Kind(string? name) => Named<WidgetKind>(name);

    private static double? Degrees(string text) =>
        double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var degrees) ? degrees : null;

    private static T? Named<T>(string? name) where T : struct, Enum =>
        Enum.TryParse<T>(name, ignoreCase: true, out var value) && Enum.IsDefined(value) && !int.TryParse(name, out _) ? value : null;
}
