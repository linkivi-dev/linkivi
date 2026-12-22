using Linkivi.Google;
using Linkivi.Google.Contracts;
using Linkivi.Playlists;
using SkiaSharp;

namespace Linkivi.Integration.Tests.Google;

/// <summary>How a document is shown and how long it lasts (applications.md, rules 129 bis and 129 ter; ADR 0045), and its pages as images.</summary>
public class GoogleDocsRulesTests
{
    private static readonly PageShape Whole = new(1.4142, 0, 0, 1, 1);

    [Theory]
    [InlineData(GoogleDocsSettings.Slow, 114)]
    [InlineData(GoogleDocsSettings.Normal, 75)]
    [InlineData(GoogleDocsSettings.Fast, 51)]
    public void Three_pages_scroll_in_the_time_of_their_speed(string speed, int seconds) =>
        Assert.Equal(seconds, Document(Whole, Whole, Whole).With(s => s with { Speed = speed }).TotalSeconds);

    [Fact]
    public void A_page_half_empty_scrolls_in_half_the_time_once_the_margins_are_cut_and_a_short_one_stays_ten_seconds()
    {
        var half = new PageShape(1.4142, 0.12, 0.08, 0.88, 0.5);

        var document = Document(half, half);

        Assert.InRange(document.TotalSeconds, 6 + (0.4 * 2 * 23), 6 + (0.5 * 2 * 23));
        Assert.Equal(52, document.With(s => s with { Trim = false }).TotalSeconds);
        Assert.Equal(10, Document(new PageShape(1.4142, 0.1, 0.1, 0.9, 0.15)).TotalSeconds);
    }

    [Fact]
    public void Whole_pages_count_their_views_one_or_two_at_a_time()
    {
        var document = Document(Whole, Whole, Whole);

        Assert.Equal((3, 60), (document.With(s => s with { Layout = GoogleDocsSettings.One }).Views, document.With(s => s with { Layout = GoogleDocsSettings.One }).TotalSeconds));
        Assert.Equal((2, 40), (document.With(s => s with { Layout = GoogleDocsSettings.Two }).Views, document.With(s => s with { Layout = GoogleDocsSettings.Two }).TotalSeconds));
    }

    [Fact]
    public void Cut_margins_keep_the_same_sides_on_every_page_and_a_blank_page_is_left_out()
    {
        var document = Document(new PageShape(1.4142, 0.12, 0.1, 0.8, 0.9), new PageShape(1.4142, 0, 0, 1, 1, Blank: true), new PageShape(1.4142, 0.2, 0.1, 0.88, 0.3));

        var scroll = document.Shown;
        var whole = document.With(s => s with { Layout = GoogleDocsSettings.One }).Shown;
        var untouched = document.With(s => s with { Trim = false }).Shown;

        Assert.Equal((2, 2, 3), (scroll.Count, whole.Count, untouched.Count));
        Assert.All(scroll, p => Assert.Equal((0.09, 0.91), (p.Left, p.Right)));
        Assert.True(scroll[1].Bottom < 0.33);
        Assert.Equal((whole[0].Top, whole[0].Bottom), (whole[1].Top, whole[1].Bottom));
        Assert.All(untouched, p => Assert.Equal((0d, 0d, 1d, 1d), (p.Left, p.Top, p.Right, p.Bottom)));
    }

    [Fact]
    public void A_document_only_lasts_too_long_once_its_pages_are_known()
    {
        var full = Document([.. Enumerable.Repeat(Whole, 100)]);

        Assert.False(full.TooLong);
        Assert.True(full.With(s => s with { Speed = GoogleDocsSettings.Slow }).TooLong);
        Assert.False(full.With(s => s with { Speed = GoogleDocsSettings.Slow, Pages = [], PageCount = 1 }).TooLong);
    }

    [Theory]
    [InlineData("exportSizeLimitExceeded")]
    [InlineData("cannotDownloadFile")]
    public void A_document_Google_does_not_give_is_refused_not_taken_for_a_breakdown(string reason) =>
        Assert.Equal(WebGoogleFiles.Refusal.NotGiven, WebGoogleFiles.Judge(System.Net.HttpStatusCode.Forbidden, $"{{\"reason\":\"{reason}\"}}"));

    [Fact]
    public void A_document_of_blank_pages_only_still_shows_them() =>
        Assert.Equal(2, Document(Whole with { Blank = true }, Whole with { Blank = true }).Shown.Count);

    [Fact]
    public void A_page_becomes_a_sharp_image_with_the_box_of_its_text()
    {
        var pdf = new FakeGoogleDocs().Pdf("doc-news");

        var (png, shape) = PdfPages.Draw(pdf, 3);
        using var image = SKBitmap.Decode(png);

        Assert.Equal(3, PdfPages.Count(pdf));
        Assert.Equal(2000, image.Width);
        Assert.InRange(shape.Ratio, 1.41, 1.42);
        Assert.InRange(shape.Left, 0.1, 0.14);
        Assert.InRange(shape.Bottom, 0.2, 0.6);
        Assert.False(shape.Blank);
    }

    [Fact]
    public void A_file_that_is_no_PDF_is_refused() =>
        Assert.Throws<GoogleFileRefusedException>(() => PdfPages.Count("not a PDF"u8.ToArray()));

    [Fact]
    public void White_paper_alone_is_a_blank_page()
    {
        using var page = new SKBitmap(200, 283);
        using (var canvas = new SKCanvas(page))
        {
            canvas.Clear(SKColors.White);
        }

        Assert.True(PdfPages.ShapeOf(page).Blank);
    }

    private static GoogleDocsSettings Document(params PageShape[] shapes) =>
        new() { Pages = shapes.Select(_ => Guid.NewGuid()).ToList(), PageCount = shapes.Length, Shapes = shapes, SecondsPerPage = 20 };
}

internal static class GoogleDocsSettingsSteps
{
    public static GoogleDocsSettings With(this GoogleDocsSettings settings, Func<GoogleDocsSettings, GoogleDocsSettings> change) => change(settings);
}
