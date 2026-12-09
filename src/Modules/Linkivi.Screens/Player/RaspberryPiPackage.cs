using System.Text.RegularExpressions;
using Linkivi.Accounts.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;

namespace Linkivi.Screens.Player;

/// <summary>
/// The Raspberry Pi player (players.md, rules 32 and 40; ADR 0028): the package built by the CI is put by hand in the folder of the
/// setting <c>RaspberryPi:Folder</c>; the newest is served at « /raspberrypi », its number at « /raspberrypi/version », and the install
/// script, with the address of the server that serves it, at « /raspberrypi/install ».
/// </summary>
internal static partial class RaspberryPiPackage
{
    public const string Path = "/raspberrypi";

    public const string VersionPath = "/raspberrypi/version";

    public const string InstallPath = "/raspberrypi/install";

    public const string ContentType = "application/vnd.debian.binary-package";

    private const string ServerMark = "@@SERVER@@";

    /// <summary>The newest package put on the server, by version, or null when there is none.</summary>
    public static Package? Latest(IConfiguration configuration)
    {
        if (configuration["RaspberryPi:Folder"] is not { Length: > 0 } folder || !Directory.Exists(folder))
        {
            return null;
        }

        return Directory.EnumerateFiles(folder, "linkivi-player_*_all.deb")
            .Select(path => (Path: path, Match: NamePattern().Match(System.IO.Path.GetFileName(path))))
            .Where(f => f.Match.Success && Version.TryParse(f.Match.Groups[1].Value, out _))
            .Select(f => new Package(new FileInfo(f.Path), f.Match.Groups[1].Value))
            .MaxBy(p => Version.Parse(p.Version));
    }

    /// <summary>
    /// The install script with the address of this server: scheme and host only, checked so that a forged « Host » header cannot
    /// put anything else in the script; null when the address is not a plain one.
    /// </summary>
    public static string? InstallScript(string scheme, HostString host)
    {
        var server = $"{scheme}://{host.Value}";
        if (scheme is not ("http" or "https") || !ServerPattern().IsMatch(server))
        {
            return null;
        }

        using var stream = typeof(RaspberryPiPackage).Assembly.GetManifestResourceStream("Linkivi.Screens.raspberrypi-install.sh")
            ?? throw new InvalidOperationException("The install script is missing from the assembly.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Replace(ServerMark, server, StringComparison.Ordinal);
    }

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(Path, (IConfiguration configuration) =>
            Latest(configuration) is { } package
                ? Results.File(package.File.FullName, ContentType, package.File.Name)
                : Results.NotFound())
            .AllowAnonymous()
            .WithMetadata(WithoutSignedInPerson.Instance)
            .ExcludeFromDescription();
        endpoints.MapGet(VersionPath, (IConfiguration configuration) =>
            Latest(configuration) is { } package
                ? Results.Json(new { version = package.Version, size = package.File.Length })
                : Results.NotFound())
            .AllowAnonymous()
            .WithMetadata(WithoutSignedInPerson.Instance)
            .ExcludeFromDescription();
        endpoints.MapGet(InstallPath, (HttpRequest request) =>
            InstallScript(request.Scheme, request.Host) is { } script
                ? Results.Text(script, "text/x-shellscript; charset=utf-8")
                : Results.BadRequest())
            .AllowAnonymous()
            .WithMetadata(WithoutSignedInPerson.Instance)
            .ExcludeFromDescription();
    }

    [GeneratedRegex(@"^linkivi-player_(\d+\.\d+\.\d+)_all\.deb$")]
    private static partial Regex NamePattern();

    [GeneratedRegex(@"^https?://[A-Za-z0-9.-]+(:[0-9]{1,5})?$")]
    private static partial Regex ServerPattern();
}

/// <summary>A package of the Raspberry Pi player and its version, read from its name.</summary>
internal sealed record Package(FileInfo File, string Version);
