namespace Linkivi.Ui;

/// <summary>The step of « Pour commencer » that a confirmation message proposes next (spec accueil.md, rule 15).</summary>
public enum StartStep
{
    CreatePlaylist,
    ConnectScreen,
}

/// <summary>
/// Where the signed-in person is in « Pour commencer ». The host answers, because only it reads the media, the playlists and
/// the screens together; the pages of the modules show the answer in their confirmation message.
/// </summary>
public interface IGettingStarted
{
    /// <summary>The step to propose, or null once a screen is connected or for a person who cannot edit.</summary>
    Task<StartStep?> NextAsync(CancellationToken cancellationToken = default);
}
