using System.Globalization;

namespace Linkivi.Ui;

/// <summary>
/// A duration typed in one field (charte « Champ numérique ») : « 1:30 » (minutes and seconds) or « 90 » (seconds).
/// </summary>
public static class DurationText
{
    /// <summary>« 0:20 », « 1:30 », « 60:00 ».</summary>
    public static string Format(int seconds) =>
        string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}");

    /// <summary>Reads « 1:30 », « 1:5 » or « 90 »; false for anything else, such as « 1:75 », « -5 » or « abc ».</summary>
    public static bool TryParse(string? text, out int seconds)
    {
        seconds = 0;
        var parts = (text ?? "").Trim().Split(':');
        if (parts.Length > 2 || parts.Any(p => p.Length is 0 or > 5 || !p.All(char.IsAsciiDigit)))
        {
            return false;
        }

        var numbers = parts.Select(p => int.Parse(p, CultureInfo.InvariantCulture)).ToArray();
        if (numbers.Length == 2 && numbers[1] > 59)
        {
            return false;
        }

        seconds = numbers.Length == 1 ? numbers[0] : (numbers[0] * 60) + numbers[1];
        return true;
    }
}
