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

    /// <summary>The notes of the version offered, and those before it, with only what concerns these types of players.</summary>
    public static (Release? Latest, IReadOnlyList<Release> Before) For(string? version, IReadOnlySet<string> types)
    {
        var known = All.Where(r => r.Version is null
                ? OfferedPlayers.IsLater(version, All.FirstOrDefault(o => o.Version is not null)?.Version ?? "0.0")
                : !OfferedPlayers.IsLater(r.Version, version))
            .Select(r => r with { Version = r.Version ?? version, Better = Only(r.Better, types), Fixed = Only(r.Fixed, types) })
            .Where(r => r.Better.Count + r.Fixed.Count > 0).ToList();
        var latest = known.FirstOrDefault() is { } first && first.Version == version ? first : null;
        return (latest, latest is null ? known : known.Skip(1).ToList());
    }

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
