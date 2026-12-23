using System.Globalization;
using Linkivi.Organizations.Console;
using Microsoft.Extensions.Localization;

namespace Linkivi.Organizations.Pages.Console;

/// <summary>How the home page of the console words its lines; the days are those of <paramref name="zone"/>, where the reader is.</summary>
public sealed class HomeWords(IStringLocalizer<ConsoleText> t, TimeZoneInfo zone, DateTimeOffset now)
{
    /// <summary>« Accueil » shows the first lines, the others behind « Voir les N autres ».</summary>
    public const int ShownTodos = 6;

    public string Today => Upper(Here(now).ToString("D", CultureInfo.CurrentCulture));

    public static string Tag(TodoKind kind) => kind switch
    {
        TodoKind.Payment => "tag tag-off",
        TodoKind.Trial or TodoKind.Cancellation => "tag tag-warn",
        TodoKind.Invitation => "tag tag-sync",
        _ => "tag",
    };

    public string Text(HomeTodo todo) => todo.Kind == TodoKind.Trial ? t["Todo_Trial", LastDay(todo.At)] : t["Todo_" + todo.Kind, Day(todo.At)];

    public string Hint(HomeTodo todo) => todo.Kind switch
    {
        TodoKind.Trial => Many("ScreensConnected", todo.Client.Screens),
        TodoKind.Invitation => t["Hint_Invitation", Day(todo.At), todo.Client.OwnerEmail ?? ""],
        _ => t["Hint_" + todo.Kind, Day(todo.At)],
    };

    /// <summary>« aujourd'hui », « demain », « le 26 décembre ».</summary>
    public string Day(DateTimeOffset at) => (Date(at).DayNumber - Date(now).DayNumber) switch
    {
        0 => t["Day_Today"],
        1 => t["Day_Tomorrow"],
        -1 => t["Day_Yesterday"],
        _ => t["Day_On", Here(at).ToString(Here(at).Year == Here(now).Year ? "M" : "d MMMM yyyy", CultureInfo.CurrentCulture)],
    };

    /// <summary>An end at midnight belongs to the day before.</summary>
    public string LastDay(DateTimeOffset end) => Day(end.AddTicks(-1));

    public string Many(string key, int count, params object[] more) => t[key + (count == 0 ? "_0" : count == 1 ? "_1" : "_n"), [count, .. more]];

    public static string Upper(string text) => text.Length == 0 ? text : char.ToUpper(text[0], CultureInfo.CurrentCulture) + text[1..];

    private DateOnly Date(DateTimeOffset at) => DateOnly.FromDateTime(Here(at).DateTime);

    private DateTimeOffset Here(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, zone);
}
