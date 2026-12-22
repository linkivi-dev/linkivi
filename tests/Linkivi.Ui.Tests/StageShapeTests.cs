namespace Linkivi.Ui.Tests;

public class StageShapeTests
{
    [Theory]
    [InlineData(4320, 7680, "--ar: 4320 / 7680; --arn: 0.5625;")]
    [InlineData(1920, 1080, "--ar: 1920 / 1080; --arn: 1.77778;")]
    [InlineData(0, 0, "")]
    [InlineData(1920, 0, "")]
    public void The_stage_takes_the_proportions_of_the_media(int width, int height, string style) =>
        Assert.Equal(style, StageShape.Style(width, height));
}
