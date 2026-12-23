using Linkivi.Screens.Contracts;
using Microsoft.Extensions.Configuration;

namespace Linkivi.Screens.Player;

internal sealed class PlayerDownloadsReader(IConfiguration configuration) : IPlayerDownloads
{
    public PlayerDownloads Read() =>
        new(AndroidApp.Apk(configuration) is { } apk ? AndroidApp.VersionOf(apk) : null, RaspberryPiPackage.Latest(configuration)?.Version);
}
