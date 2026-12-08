using Linkivi.Screens;
using Linkivi.Screens.Scenes;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>The rules of the scenes that need no database (scenes.md, rules 5 to 7 and 15).</summary>
public class SceneRulesTests
{
    [Fact]
    public void Without_the_split_application_only_full_is_offered_and_new_scenes_are_full()
    {
        Assert.Equal([SceneLayout.Full], SceneRules.Offered(split: false));
        Assert.Equal(5, SceneRules.Offered(split: true).Count);
        Assert.Equal(SceneLayout.Full, SceneRules.Default(split: false));
        Assert.Equal(SceneLayout.Halves, SceneRules.Default(split: true));
    }

    [Theory]
    [InlineData(SceneLayout.Full, ScreenOrientation.Landscape, 0, "PartWhole", 1920, 1080)]
    [InlineData(SceneLayout.ThirdTwoThirds, ScreenOrientation.Landscape, 1, "PartColumnLast", 1280, 1080)]
    [InlineData(SceneLayout.Halves, ScreenOrientation.Landscape, 0, "PartColumnFirst", 960, 1080)]
    [InlineData(SceneLayout.Thirds, ScreenOrientation.Landscape, 1, "PartColumnMiddle", 640, 1080)]
    [InlineData(SceneLayout.Thirds, ScreenOrientation.Portrait, 2, "PartRowLast", 1080, 640)]
    [InlineData(SceneLayout.TwoThirdsThird, ScreenOrientation.Portrait, 0, "PartRowFirst", 1080, 1280)]
    public void Each_part_has_its_name_and_its_size_in_full_HD(SceneLayout layout, ScreenOrientation orientation, int index, string name, int width, int height)
    {
        Assert.Equal(name, SceneRules.PartName(orientation, layout, index));
        Assert.Equal((width, height), SceneRules.PartSize(orientation, layout, index));
    }

    [Fact]
    public void Changing_the_layout_keeps_the_playlists_in_order_and_forgets_those_beyond()
    {
        var (a, b, c) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var scene = new Scene { Name = "Accueil", Layout = SceneLayout.Thirds };
        scene.SetParts([a, b, c]);

        scene.Layout = SceneLayout.Halves;
        scene.SetParts(scene.Parts.Count == 2 ? scene.Parts : [scene.Part1, scene.Part2, scene.Part3]);

        Assert.Equal([a, b], scene.Parts);
        Assert.Null(scene.Part3);
    }

    [Fact]
    public void A_frozen_scene_reads_back_as_written()
    {
        var frozen = new FrozenScene(Guid.NewGuid(), SceneLayout.ThirdTwoThirds, [Guid.NewGuid(), null], "");

        var read = Assert.Single(SceneRules.Read(SceneRules.Write([frozen])));

        Assert.Equal((frozen.Id, frozen.Layout), (read.Id, read.Layout));
        Assert.Equal(frozen.Parts, read.Parts);
        Assert.Equal("", SceneRules.Write([]));
        Assert.Empty(SceneRules.Read(""));
    }
}
