using System.Collections.Concurrent;
using Linkivi.Screens.Player;
using Microsoft.Extensions.Configuration;

namespace Linkivi.Screens.Updates;

/// <summary>
/// The versions of the players put on the server (players.md, rules 27 bis and 40). The version of the APK is read inside it: once per file,
/// since every page counts the players to update.
/// </summary>
internal sealed class OfferedPlayers(IConfiguration configuration)
{
    public const string Android = "androidtv";

    public const string RaspberryPi = "raspberry";

    private readonly ConcurrentDictionary<(string Path, long Length, DateTime Written), string?> read = new();

    /// <summary>The version offered to a type of player; null for a browser, or when nothing is on the server.</summary>
    public string? For(string? playerType) => playerType switch
    {
        Android => AndroidApp.Apk(configuration) is { } apk ? read.GetOrAdd((apk.FullName, apk.Length, apk.LastWriteTimeUtc), _ => AndroidApp.VersionOf(apk)) : null,
        RaspberryPi => RaspberryPiPackage.Latest(configuration)?.Version,
        _ => null,
    };

    /// <summary>« 1.0.478 » is later than « 1.0.457 », number by number; false for anything unreadable.</summary>
    public static bool IsLater(string? version, string? than) =>
        Version.TryParse(version, out var a) && Version.TryParse(than, out var b) && a > b;
}
