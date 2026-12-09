using Linkivi.Playlists.Contracts;

namespace Linkivi.Playlists.Pages;

/// <summary>A scene added to a playlist as a content, for its duration (scenes.md, rules 18 and 19).</summary>
public partial class PlaylistPage
{
    /// <summary>The scenes of the add window, by name.</summary>
    private IReadOnlyList<SceneSummary> sceneChoices = [];

    private async Task PickSceneAsync()
    {
        if (!Guid.TryParse(Form("SceneId"), out var scene))
        {
            dialogError = T["NothingChosenScene"].Value;
            return;
        }

        var (outcome, playing) = await SceneContents.AddAsync(scene, Id, Position - 1);
        if (outcome == PlaylistOutcome.InUse)
        {
            dialogError = T["SceneLoopRefused", playing ?? ""].Value;
            return;
        }

        await AfterAsync(outcome, "?done=Added");
    }
}
