namespace Linkivi.Ui;

/// <summary>
/// A line of the usage bubble: what uses the item or shows it, where to open it, a word on the right, and either a state
/// dot (<c>ok</c>, <c>wait</c>, <c>off</c>) or an icon (interface.md, rule 12).
/// </summary>
public sealed record UsageRow(string Name, string Href, string Sub, string? Dot = null, string? Icon = null)
{
    /// <summary>The word on the right is greyed when it says « nothing », such as « sur aucun écran ».</summary>
    public bool Faint { get; init; }

    /// <summary>Said to screen readers in place of the dot.</summary>
    public string? DotLabel { get; init; }
}
