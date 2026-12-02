using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

[Trait("Category", "E2E")]
public class MediaTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task P1_P2_an_owner_imports_two_photos_and_a_pdf_renames_one_then_deletes_it()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Menu principal" }).GetByRole(AriaRole.Link, new() { Name = "Médias" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/media$"));
        await Assertions.Expect(page.GetByText("Aucun média pour l'instant")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "medias-vide");

        await page.GetByRole(AriaRole.Link, new() { Name = "Importer", Exact = true }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Choisir des fichiers").SetInputFilesAsync(
        [
            new FilePayload { Name = "IMG_2041.jpg", MimeType = "image/jpeg", Buffer = Image(1920, 1080, SKColors.SteelBlue, SKEncodedImageFormat.Jpeg) },
            new FilePayload { Name = "Hall.png", MimeType = "image/png", Buffer = Image(1080, 1920, SKColors.DarkOrange, SKEncodedImageFormat.Png) },
            new FilePayload { Name = "Rapport annuel.pdf", MimeType = "application/pdf", Buffer = "%PDF-1.7"u8.ToArray() },
        ]);
        await RunningLinkivi.CaptureAsync(page, "medias-importer");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Importer" }).ClickAsync();

        var status = page.GetByRole(AriaRole.Status);
        await Assertions.Expect(status).ToContainTextAsync("2 fichiers importés, 1 refusé(s).");
        await Assertions.Expect(status).ToContainTextAsync("Type non pris en charge");
        var cards = page.Locator(".media-card");
        await Assertions.Expect(cards).ToHaveCountAsync(2);
        await Assertions.Expect(cards.First).ToContainTextAsync("Hall");
        await Assertions.Expect(cards.First).ToContainTextAsync("1080 × 1920");
        await Assertions.Expect(cards.First.Locator("img")).ToHaveJSPropertyAsync("naturalWidth", 400);
        var content = await page.Locator(".page-full").BoundingBoxAsync();
        Assert.True(content!.Width >= 1000, $"The page uses {content.Width} px of 1040.");
        await RunningLinkivi.CaptureAsync(page, "medias");

        await page.GetByRole(AriaRole.Link, new() { Name = "Ouvrir IMG_2041" }).ClickAsync();
        await Assertions.Expect(dialog.GetByText("Image JPEG")).ToBeVisibleAsync();
        await Assertions.Expect(dialog.GetByText("Aucune liste")).ToBeVisibleAsync();
        await Assertions.Expect(dialog.Locator(".viewer-count")).ToHaveTextAsync("2 sur 2");
        await dialog.GetByLabel("Nom").FillAsync("Façade");
        var preview = await dialog.Locator(".preview-stage").BoundingBoxAsync();
        Assert.True(preview!.Width >= 650, $"The preview is {preview.Width} px wide.");
        await RunningLinkivi.CaptureAsync(page, "medias-fenetre");
        await dialog.GetByLabel("Nom").PressAsync("Tab");
        await Assertions.Expect(status).ToHaveTextAsync("Nom enregistré.");
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading, new() { Level = 2 })).ToHaveTextAsync("Façade");
        await dialog.Locator(".modal-foot").GetByRole(AriaRole.Link, new() { Name = "Fermer" }).ClickAsync();
        await Assertions.Expect(cards.Nth(1)).ToContainTextAsync("Façade");

        await page.GetByRole(AriaRole.Link, new() { Name = "Ouvrir Façade" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Supprimer" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading)).ToHaveTextAsync("Supprimer « Façade » ?");
        await RunningLinkivi.CaptureAsync(page, "medias-supprimer");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Supprimer" }).ClickAsync();
        await Assertions.Expect(status).ToHaveTextAsync("Média supprimé.");
        await Assertions.Expect(cards).ToHaveCountAsync(1);

        await page.GetByRole(AriaRole.Searchbox).FillAsync("hal");
        await page.GetByRole(AriaRole.Searchbox).PressAsync("Enter");
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("q=hal"));
        await Assertions.Expect(cards).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task On_a_phone_the_library_shows_two_thumbnails_per_row()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(375, 760);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/media?import=true");
        await page.GetByRole(AriaRole.Dialog).GetByLabel("Choisir des fichiers").SetInputFilesAsync(
            Enumerable.Range(1, 3).Select(i => new FilePayload { Name = $"Photo d'équipe numéro {i} très longue.png", MimeType = "image/png", Buffer = Image(800, 600, SKColors.SeaGreen, SKEncodedImageFormat.Png) }));
        await page.GetByRole(AriaRole.Button, new() { Name = "Importer" }).ClickAsync();

        await Assertions.Expect(page.Locator(".media-card")).ToHaveCountAsync(3);
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        var tops = await page.Locator(".media-card").EvaluateAllAsync<double[]>("cards => cards.map(c => c.getBoundingClientRect().top)");
        Assert.Equal(tops[0], tops[1]);
        Assert.True(tops[2] > tops[0]);
        await RunningLinkivi.CaptureAsync(page, "medias-telephone");
    }

    internal static byte[] Image(int width, int height, SKColor color, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(color);
            using var paint = new SKPaint { Color = SKColors.White.WithAlpha(90) };
            canvas.DrawCircle(width * 0.7f, height * 0.4f, Math.Min(width, height) / 4f, paint);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 85);
        return data.ToArray();
    }
}
