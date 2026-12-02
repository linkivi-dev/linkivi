using Linkivi.Media.Images;
using SkiaSharp;

namespace Linkivi.Integration.Tests.Media;

/// <summary>What the server makes of a retouch (spec medias.md, rule 14), the same as the editor's preview draws.</summary>
public class ImageRetouchTests
{
    [Fact]
    public void A_quarter_turn_right_puts_the_left_side_on_top_and_a_mirror_applies_to_the_image_as_turned()
    {
        var halves = Halves(40, 20, SKColors.Red, SKColors.Blue);

        using var turned = Decode(ImageRetouch.Apply(halves, new Retouch(QuarterTurns: 1))!);
        using var mirrored = Decode(ImageRetouch.Apply(halves, new Retouch(QuarterTurns: 1, FlipVertical: true))!);
        using var back = Decode(ImageRetouch.Apply(halves, new Retouch(QuarterTurns: -3))!);

        Assert.Equal((20, 40), (turned.Width, turned.Height));
        Assert.True(IsRed(turned.GetPixel(10, 5)) && IsBlue(turned.GetPixel(10, 35)));
        Assert.True(IsBlue(mirrored.GetPixel(10, 5)) && IsRed(mirrored.GetPixel(10, 35)));
        Assert.True(IsRed(back.GetPixel(10, 5)));
    }

    [Fact]
    public void A_format_takes_the_largest_centred_frame_and_a_frame_moved_is_kept_within_the_image()
    {
        var wide = new Retouch(Ratio: 1);
        var moved = new Retouch(Crop: new CropBox(0.5, -0.2, 0.8, 0.5));

        Assert.Equal(SKRect.Create(50, 0, 100, 100), ImageRetouch.CropRect(200, 100, wide));
        Assert.Equal(SKRect.Create(0, 25, 100, 50), ImageRetouch.CropRect(100, 100, new Retouch(Ratio: 2)));
        Assert.Equal(new SKRect(100, 0, 200, 30), ImageRetouch.CropRect(200, 100, moved));
        Assert.Equal(SKRect.Create(0, 0, 200, 100), ImageRetouch.CropRect(200, 100, new Retouch(Ratio: 99).Bounded()));
    }

    [Fact]
    public void Straightening_enlarges_the_image_just_enough_to_leave_no_empty_corner()
    {
        Assert.Equal(1f, ImageRetouch.Fill(160, 90, 0));
        Assert.Equal((float)((160 * Math.Sin(Math.PI / 4)) + (90 * Math.Cos(Math.PI / 4))) / 90, ImageRetouch.Fill(160, 90, -45), 4);
        using var straightened = Decode(ImageRetouch.Apply(Halves(40, 40, SKColors.Red, SKColors.Red), new Retouch(Straighten: 30))!);
        Assert.True(IsRed(straightened.GetPixel(0, 0)) && IsRed(straightened.GetPixel(39, 39)));
    }

    [Fact]
    public void The_colours_follow_the_css_filters_of_the_preview()
    {
        var grey = Halves(4, 4, new SKColor(100, 100, 100), new SKColor(100, 100, 100));

        using var adjusted = Decode(ImageRetouch.Apply(grey, new Retouch(Brightness: 20, Contrast: 50))!);
        using var greyed = Decode(ImageRetouch.Apply(Halves(4, 4, SKColors.Red, SKColors.Red), new Retouch(Saturation: -100))!);
        var expected = (((100 / 255.0 * 1.2) - 0.5) * 1.5 + 0.5) * 255;

        Assert.InRange(adjusted.GetPixel(1, 1).Red, (byte)(expected - 2), (byte)(expected + 2));
        Assert.InRange(greyed.GetPixel(1, 1).Red, (byte)52, (byte)56);
        Assert.Equal(greyed.GetPixel(1, 1).Red, greyed.GetPixel(1, 1).Green);
        Assert.Null(ImageRetouch.Colours(new Retouch()));
    }

    [Fact]
    public void The_file_keeps_its_format_and_an_unreadable_file_gives_nothing()
    {
        Assert.Equal(SKEncodedImageFormat.Png, Format(ImageRetouch.Apply(Halves(8, 8, SKColors.Red, SKColors.Blue), new Retouch(QuarterTurns: 2))!));
        Assert.Equal(SKEncodedImageFormat.Jpeg, Format(ImageRetouch.Apply(MediaSteps.Jpeg(8, 8), new Retouch())!));
        Assert.Null(ImageRetouch.Apply("not an image"u8.ToArray(), new Retouch()));
    }

    private static byte[] Halves(int width, int height, SKColor left, SKColor right)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            using var paint = new SKPaint { Color = left };
            canvas.DrawRect(0, 0, width / 2f, height, paint);
            paint.Color = right;
            canvas.DrawRect(width / 2f, 0, width / 2f, height, paint);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static SKBitmap Decode(byte[] file) => SKBitmap.Decode(file);

    private static SKEncodedImageFormat Format(byte[] file)
    {
        using var codec = SKCodec.Create(new MemoryStream(file));
        return codec.EncodedFormat;
    }

    private static bool IsRed(SKColor colour) => colour.Red > 200 && colour.Blue < 60;

    private static bool IsBlue(SKColor colour) => colour.Blue > 200 && colour.Red < 60;
}
