using Linkivi.Playlists.Compositions;
using Linkivi.Playlists.Contracts;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>The sizes of the parts of a scene and the shapes of pages (compositions.md, rules 2 bis and 2 quater).</summary>
public class CompositionFormatsTests
{
    [Theory]
    [InlineData(false, new[] { 1, 2 }, 0, 639, 1080)]
    [InlineData(false, new[] { 1, 2 }, 1, 1277, 1080)]
    [InlineData(false, new[] { 1, 1 }, 0, 958, 1080)]
    [InlineData(false, new[] { 1, 1, 1 }, 2, 637, 1080)]
    [InlineData(true, new[] { 2, 1 }, 0, 1080, 1277)]
    [InlineData(false, new[] { 1 }, 0, 1920, 1080)]
    public void A_part_shares_the_long_side_between_lines_of_4_px(bool portrait, int[] weights, int index, int w, int h) =>
        Assert.Equal((w, h), SceneParts.Size(portrait, weights, index));

    [Fact]
    public void Shapes_within_10_percent_are_the_same_and_thirds_use_the_narrow_column()
    {
        Assert.True(SceneParts.SameShape(639, 1080, 637, 1080));
        Assert.True(SceneParts.SameShape(1000, 1080, 958, 1080));
        Assert.False(SceneParts.SameShape(1920, 1080, 958, 1080));
        Assert.False(SceneParts.SameShape(0, 1080, 958, 1080));
        Assert.Equal("col1", CompositionFormats.NearestKey(637, 1080));
        Assert.Equal("row3", CompositionFormats.PartKey(1080, 1277));
        Assert.Null(CompositionFormats.PartKey(1920, 1080));
        Assert.Equal(6, CompositionFormats.Parts.Select(p => (p.W, p.H)).Distinct().Count());
    }
}
