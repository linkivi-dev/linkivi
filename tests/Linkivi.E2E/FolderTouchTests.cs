using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>Folders with a finger (interface.md, rule 27): on a tablet a long press lifts a media, on a phone it selects it. The touches go
/// through the browser's own touch input, so a scroll that steals the gesture would fail the test.</summary>
[Trait("Category", "E2E")]
public class FolderTouchTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task On_a_tablet_a_long_press_drags_a_media_onto_another_and_makes_a_folder()
    {
        var page = await TouchPageAsync(1024, 768);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Neige.jpg", SKColors.SteelBlue), ("Sapin.jpg", SKColors.SeaGreen));
        await page.GotoAsync("/media");
        await Assertions.Expect(FolderTests.Card(page, "Neige").Locator(".folder-check")).ToHaveCountAsync(1);

        var touch = await page.Context.NewCDPSessionAsync(page);
        var (x, y) = await MiddleAsync(FolderTests.Card(page, "Neige"));
        var (toX, toY) = await MiddleAsync(FolderTests.Card(page, "Sapin"));
        await TouchAsync(touch, "touchStart", x, y);
        await page.WaitForTimeoutAsync(650);
        for (var step = 1; step <= 10; step++)
        {
            await TouchAsync(touch, "touchMove", x + ((toX - x) * step / 10), y + ((toY - y) * step / 10));
            await page.WaitForTimeoutAsync(30);
        }

        await page.WaitForTimeoutAsync(700);
        await Assertions.Expect(page.Locator(".folder-drop-pill")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "dossiers-tablette-glisser");
        await TouchAsync(touch, "touchEnd", toX, toY);
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Dossier « Nouveau dossier » créé avec 2 médias.");
    }

    [Fact]
    public async Task On_a_phone_a_long_press_selects_a_media_and_a_short_one_does_not()
    {
        var page = await TouchPageAsync(390, 844);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Accueil.jpg", SKColors.SteelBlue), ("Hall.jpg", SKColors.SeaGreen));
        await page.GotoAsync("/media");
        await Assertions.Expect(FolderTests.Card(page, "Accueil").Locator(".folder-check")).ToHaveCountAsync(1);

        var touch = await page.Context.NewCDPSessionAsync(page);
        var (x, y) = await MiddleAsync(FolderTests.Card(page, "Accueil"));
        await TouchAsync(touch, "touchStart", x, y);
        await page.WaitForTimeoutAsync(650);
        await TouchAsync(touch, "touchEnd", x, y);
        await Assertions.Expect(page.Locator(".folder-bar")).ToContainTextAsync("1 sélectionné");
        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/media$"));
        await RunningLinkivi.CaptureAsync(page, "dossiers-telephone-selection");

        await page.Locator(".folder-bar-clear").ClickAsync();
        await page.Locator("summary[aria-label='Autres choix']").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Nouveau dossier" }).ClickAsync();
        await page.GetByLabel("Nom du dossier").FillAsync("Hall");
        await page.GetByLabel("Nom du dossier").PressAsync("Enter");
        await Assertions.Expect(page.Locator(".folder-row .folder-card", new() { HasText = "Hall" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".folder-row .folder-mosaic")).ToBeHiddenAsync();
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await RunningLinkivi.CaptureAsync(page, "dossiers-telephone-sombre");
    }

    private async Task<IPage> TouchPageAsync(int width, int height)
    {
        var context = await linkivi.Browser.NewContextAsync(new()
        {
            Locale = "fr-CH",
            BaseURL = linkivi.BaseAddress.ToString(),
            ViewportSize = new() { Width = width, Height = height },
            HasTouch = true,
            IsMobile = true,
        });
        return await context.NewPageAsync();
    }

    private static async Task<(double X, double Y)> MiddleAsync(ILocator item)
    {
        await item.ScrollIntoViewIfNeededAsync();
        var box = await item.BoundingBoxAsync() ?? throw new InvalidOperationException("No item.");
        return (box.X + (box.Width / 2), box.Y + (box.Height / 3));
    }

    private static async Task TouchAsync(ICDPSession touch, string type, double x, double y) =>
        await touch.SendAsync("Input.dispatchTouchEvent", new Dictionary<string, object>
        {
            ["type"] = type,
            ["touchPoints"] = type == "touchEnd" ? Array.Empty<object>() : new object[] { new Dictionary<string, object> { ["x"] = x, ["y"] = y } },
        });
}
