namespace Linkivi.Screens.Contracts;

/// <summary>The versions the server offers to the players that install themselves; null when nothing is offered.</summary>
public sealed record PlayerDownloads(string? AndroidTv, string? RaspberryPi);

public interface IPlayerDownloads
{
    PlayerDownloads Read();
}
