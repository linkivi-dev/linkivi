using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;

namespace Linkivi.Screens.Player;

/// <summary>
/// The build of the web player the server serves (players.md, rule 11 bis): a short fingerprint of <c>player/player.js</c>, read once since
/// a new player only arrives with a new server. A player running another build reloads its page. Null without a compiled player.
/// </summary>
internal sealed class PlayerBuild(IWebHostEnvironment environment)
{
    private readonly Lazy<string?> build = new(() =>
    {
        var file = environment.WebRootFileProvider.GetFileInfo("player/player.js");
        if (!file.Exists)
        {
            return null;
        }

        using var stream = file.CreateReadStream();
        return Convert.ToHexStringLower(SHA256.HashData(stream))[..12];
    });

    public string? Current => build.Value;
}
