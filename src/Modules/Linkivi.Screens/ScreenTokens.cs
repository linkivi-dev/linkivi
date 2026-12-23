using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace Linkivi.Screens;

/// <summary>Codes, secrets and their hashes (ADR 0010).</summary>
internal static class ScreenTokens
{
    public const int CodeLength = 6;

    /// <summary>Six digits, the first one never 0 so that the code reads the same everywhere.</summary>
    public static string NewCode() => RandomNumberGenerator.GetInt32(100_000, 1_000_000).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>32 random bytes: the secret of a pairing request, then the screen's token.</summary>
    public static string NewSecret() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    public static string Hash(string secret) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    /// <summary>What the person typed, without spaces: « 482 913 » is « 482913 ».</summary>
    public static string? Normalize(string? typed)
    {
        var digits = new string((typed ?? "").Where(c => !char.IsWhiteSpace(c)).ToArray());
        return digits.Length == CodeLength && digits.All(char.IsAsciiDigit) ? digits : null;
    }
}

/// <summary>
/// What a screen must show, as one short value: its name (neutral screen), its playlist, the
/// playlist's published revision and the turn of a portrait screen. It changes whenever the device has something new to show (rule 13).
/// </summary>
internal static class ScreenRevision
{
    /// <summary>
    /// A landscape screen keeps the revision it had before screens had a format, and a screen without schedules the one it had
    /// before them; with schedules, the agenda and the published revision of each programmed playlist count (ADR 0020), and the
    /// moment « Rallumer » keeps it awake until (ADR 0021); with widgets, the published widgets (ecrans.md, rule 50); in a
    /// synchronized zone, the synchronization (players.md, rule 28); while someone keeps it asleep, that standby (ecrans.md, rule 53).
    /// </summary>
    public static string Of(
        string name, Guid? playlistId, int? publishedRevision, ScreenShape shape, string agenda = "", Func<Guid, int?>? revisions = null, DateTimeOffset? awake = null,
        string widgets = "", bool sync = false, Guid? sceneId = null, string scenes = "", string standby = "") =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{name}\n{playlistId:N}\n{publishedRevision}{(shape.Degrees == 0 ? "" : $"\n{shape.Degrees}")}{Mirror(shape)}{AgendaPart(agenda, revisions)}{(awake is { } until ? $"\nawake:{until.UtcTicks}" : "")}{(widgets.Length == 0 ? "" : $"\nwidgets:{widgets}")}{(sync ? "\nsync" : "")}{ScenePart(sceneId, scenes, revisions)}{standby}")))[..16];

    /// <summary>The standby asked by hand, over once <paramref name="now"/> passed its end.</summary>
    public static string Standby(Screen screen, DateTimeOffset now) =>
        screen.SleepsByHand(now) ? $"\nsleep:{screen.SleepSince?.UtcTicks}:{screen.SleepUntil?.UtcTicks}" : "";

    /// <summary>A screen without scene keeps its revision; with scenes, the scene shown, the frozen scenes and their parts' revisions count (ADR 0027).</summary>
    private static string ScenePart(Guid? sceneId, string scenes, Func<Guid, int?>? revisions) =>
        scenes.Length == 0 && sceneId is null ? ""
            : $"\nscene:{sceneId:N}\n{scenes}\n{string.Join(',', Scenes.SceneRules.Read(scenes).SelectMany(s => s.Parts).OfType<Guid>().Distinct().Select(p => $"{p:N}:{revisions?.Invoke(p)}"))}";

    private static string Mirror(ScreenShape shape) => shape.MirrorX || shape.MirrorY ? $"\nmirror:{(shape.MirrorX ? "x" : "")}{(shape.MirrorY ? "y" : "")}" : "";

    private static string AgendaPart(string agenda, Func<Guid, int?>? revisions) =>
        agenda.Length == 0 ? ""
            : $"\n{agenda}\n{string.Join(',', Schedules.Agenda.Read(agenda).Select(s => s.Playlist).OfType<Guid>().Distinct().Select(p => $"{p:N}:{revisions?.Invoke(p)}"))}";
}
