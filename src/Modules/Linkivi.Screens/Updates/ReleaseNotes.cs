using System.Globalization;
using System.Text.Json;

namespace Linkivi.Screens.Updates;

/// <summary>
/// What each version of the players brings (ecrans.md, rule 64), written for the clients in « releases.json », the latest first. The number of a
/// version is given by its build, after its notes are written: the first entry may have none, and then stands for any later version (ADR 0052).
/// </summary>
internal static class ReleaseNotes
{
    public static readonly IReadOnlyList<Release> All = Read();

    /// <summary>The notes of the version offered, then those before it, with only what concerns these types of players.</summary>
    public static IReadOnlyList<Release> For(string? version, IReadOnlySet<string> types) =>
        All.Where(r => r.Version is null ? IsUnnumbered(version) : !OfferedPlayers.IsLater(r.Version, version))
            .Select(r => r with { Version = r.Version ?? version, Better = Only(r.Better, types), Fixed = Only(r.Fixed, types) })
            .Where(r => r.Better.Count + r.Fixed.Count > 0).ToList();

    /// <summary>The day of this version, whatever players its notes concern.</summary>
    public static DateOnly? DateOf(string version) =>
        All.FirstOrDefault(r => r.Version is null ? IsUnnumbered(version) : r.Version == version)?.Date;

    /// <summary>Later than every version with a number: the notes without one are its own.</summary>
    private static bool IsUnnumbered(string? version) =>
        OfferedPlayers.IsLater(version, All.FirstOrDefault(r => r.Version is not null)?.Version ?? "0.0");

    private static List<ReleaseNote> Only(IReadOnlyList<ReleaseNote> notes, IReadOnlySet<string> types) =>
        notes.Where(n => n.Player is null ? types.Count > 0 : types.Contains(n.Player)).ToList();

    private static List<Release> Read()
    {
        using var stream = typeof(ReleaseNotes).Assembly.GetManifestResourceStream("Linkivi.Screens.releases.json")
            ?? throw new InvalidOperationException("The notes of the versions are missing from the assembly.");
        return JsonSerializer.Deserialize<List<Release>>(stream, JsonSerializerOptions.Web) ?? [];
    }
}

public sealed record Release(string? Version, DateOnly Date, IReadOnlyList<ReleaseNote> Better, IReadOnlyList<ReleaseNote> Fixed);

/// <summary>A line of the notes; <paramref name="Player"/> is the type of player it concerns, null for all.</summary>
public sealed record ReleaseNote(string Fr, string En, string? Player = null)
{
    public string Text => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr" ? Fr : En;
}
