using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>The viewer and the image editor (spec medias.md, rules 13 and 14).</summary>
[Trait("Category", "E2E")]
public class ViewerTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task P13_the_keyboard_goes_from_one_media_to_the_next_and_a_name_left_for_an_arrow_is_saved()
    {
        var page = await LibraryAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        var count = dialog.Locator(".viewer-count");

        await page.EvaluateAsync("() => { window.samePage = true; }");
        await page.GetByRole(AriaRole.Link, new() { Name = "Ouvrir Coucher" }).ClickAsync();
        await page.WaitForURLAsync(new Regex("open="));
        await Assertions.Expect(count).ToHaveTextAsync("1 sur 3");
        await Assertions.Expect(dialog.Locator(".strip-item")).ToHaveCountAsync(3);
        await RunningLinkivi.CaptureAsync(page, "medias-visionneuse");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await page.Locator(".modal-foot .btn-secondary").EvaluateAsync("b => Promise.all(b.getAnimations().map(a => a.finished))");
        await RunningLinkivi.CaptureAsync(page, "medias-visionneuse-sombre");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await PressAsync(page, "ArrowRight");
        await Assertions.Expect(count).ToHaveTextAsync("2 sur 3");
        await PressAsync(page, "ArrowRight");
        await Assertions.Expect(count).ToHaveTextAsync("3 sur 3");
        await page.Keyboard.PressAsync("ArrowRight");
        await Assertions.Expect(count).ToHaveTextAsync("3 sur 3");
        await PressAsync(page, "ArrowLeft");
        await Assertions.Expect(count).ToHaveTextAsync("2 sur 3");
        await page.GoBackAsync();
        await Assertions.Expect(count).ToHaveTextAsync("3 sur 3");
        await page.GoForwardAsync();
        await Assertions.Expect(count).ToHaveTextAsync("2 sur 3");
        Assert.True(await page.EvaluateAsync<bool>("() => window.samePage === true"), "The library was reloaded behind the viewer (rule 13 bis).");

        await dialog.GetByLabel("Nom").FillAsync("Vue sur le lac");
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Média suivant" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("Nom enregistré.");
        await Assertions.Expect(count).ToHaveTextAsync("3 sur 3");
        await PressAsync(page, "Escape");
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/media(\\?done=Renamed)?$"));
        await Assertions.Expect(page.Locator(".media-card").Nth(1)).ToContainTextAsync("Vue sur le lac");

        await page.GotoAsync("/media?type=image&sort=name");
        await page.GetByRole(AriaRole.Link, new() { Name = "Ouvrir Coucher" }).ClickAsync();
        await page.WaitForURLAsync(new Regex("open="));
        await Assertions.Expect(count).ToHaveTextAsync("1 sur 3");
        await PressAsync(page, "ArrowRight");
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading, new() { Level = 2 })).ToHaveTextAsync("Façade");
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("type=image&sort=name"));
    }

    [Fact]
    public async Task P14_an_image_is_cropped_turned_and_brightened_then_copied_and_brought_back_to_its_original()
    {
        var page = await LibraryAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        var status = page.GetByRole(AriaRole.Status);

        await page.GetByRole(AriaRole.Link, new() { Name = "Ouvrir Façade" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Retoucher l'image" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading, new() { Level = 2 })).ToHaveTextAsync("Retoucher « Façade »");
        await Assertions.Expect(dialog.Locator("canvas")).ToBeVisibleAsync();
        await dialog.GetByText("1:1", new() { Exact = true }).ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Pivoter à droite" }).ClickAsync();
        await dialog.GetByLabel("Luminosité").FillAsync("20");
        await Assertions.Expect(dialog.Locator("[data-editor-size]")).ToHaveTextAsync("Résultat : 900 × 900");
        await Assertions.Expect(dialog.Locator("output[for=edit-brightness]")).ToHaveTextAsync("+20");
        await RunningLinkivi.CaptureAsync(page, "medias-retouche");

        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer", Exact = true }).ClickAsync();
        await Assertions.Expect(status).ToHaveTextAsync("Image enregistrée.");
        await Assertions.Expect(dialog.GetByText("900 × 900")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".media-card")).ToHaveCountAsync(3);

        await dialog.GetByRole(AriaRole.Link, new() { Name = "Retoucher l'image" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer une copie" }).ClickAsync();
        await Assertions.Expect(status).ToHaveTextAsync("Copie enregistrée.");
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading, new() { Level = 2 })).ToHaveTextAsync("Façade (copie)");
        await Assertions.Expect(page.Locator(".media-card")).ToHaveCountAsync(4);

        await page.GotoAsync("/media");
        await page.GetByRole(AriaRole.Link, new() { Name = "Ouvrir Façade", Exact = true }).ClickAsync();
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Retoucher l'image" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Revenir à l'original" }).ClickAsync();
        await Assertions.Expect(status).ToHaveTextAsync("Image d'origine rétablie.");
        await Assertions.Expect(dialog.GetByText("1600 × 900")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".media-card")).ToHaveCountAsync(4);
    }

    [Fact]
    public async Task On_a_phone_the_viewer_shows_the_media_first_and_fits_the_width()
    {
        var page = await LibraryAsync();
        await page.SetViewportSizeAsync(375, 760);
        await page.GetByRole(AriaRole.Link, new() { Name = "Ouvrir Façade" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog).Locator(".viewer-count")).ToBeVisibleAsync();
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "medias-visionneuse-telephone");
    }

    /// <summary>A key that opens another page: it waits for the script of the page shown, and the next key for the page it opens.</summary>
    private static async Task PressAsync(IPage page, string key)
    {
        await page.WaitForLoadStateAsync(LoadState.Load);
        var from = page.Url;
        await page.Keyboard.PressAsync(key);
        await page.WaitForURLAsync(url => url != from);
    }

    /// <summary>A new company with three images: « Coucher » (the newest), « Hall », « Façade » (1600 × 900).</summary>
    private async Task<IPage> LibraryAsync()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var count = 0;
        foreach (var (name, width, height, color) in new[] { ("Façade", 1600, 900, SKColors.SteelBlue), ("Hall", 900, 1600, SKColors.DarkOrange), ("Coucher", 1200, 800, SKColors.IndianRed) })
        {
            await page.GotoAsync("/media?import=true");
            await page.GetByRole(AriaRole.Dialog).GetByLabel("Choisir des fichiers").SetInputFilesAsync(
                new FilePayload { Name = name + ".jpg", MimeType = "image/jpeg", Buffer = MediaTests.Image(width, height, color, SKEncodedImageFormat.Jpeg) });
            await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = "Importer" }).ClickAsync();
            await Assertions.Expect(page.Locator(".media-card")).ToHaveCountAsync(++count, new() { Timeout = 30_000 });
        }

        // Before the scripts of the page are there, a card is a plain link that opens the viewer by loading the page.
        await page.WaitForLoadStateAsync(LoadState.Load);
        return page;
    }
}
