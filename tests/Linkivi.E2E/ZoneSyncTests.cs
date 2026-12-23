using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>
/// Synchronized screens of a zone (organisations.md, rule 21 bis; players.md, rules 28 to 30): the switch on the Zones page,
/// « Publier », then two players connected at different moments show the same image at the same time.
/// </summary>
[Trait("Category", "E2E")]
public class ZoneSyncTests(RunningLinkivi linkivi)
{
    /// <summary>The colour in the middle of the image on the screen, as « r,g,b ».</summary>
    private const string ShownColor = """
        (() => {
          const image = document.querySelector(".layer.visible");
          if (!image || !image.naturalWidth) return "";
          const canvas = document.createElement("canvas");
          canvas.width = canvas.height = 1;
          const context = canvas.getContext("2d");
          context.drawImage(image, image.naturalWidth / 2, image.naturalHeight / 2, 1, 1, 0, 0, 1, 1);
          return Array.from(context.getImageData(0, 0, 1, 1).data).slice(0, 3).join(",");
        })()
        """;

    [Fact]
    public async Task Two_screens_of_a_synchronized_zone_show_the_same_image_at_the_same_time()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Rouge.jpg", SKColors.Firebrick), ("Bleu.jpg", SKColors.RoyalBlue));
        await ScreenTests.CreatePlaylistAsync(page, "Accueil");
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Image" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).Locator(".tile").Nth(1).ClickAsync();
        await page.Locator("[data-picker-add]").ClickAsync();
        await Assertions.Expect(page.Locator(".content-row")).ToHaveCountAsync(2);
        var first = await ConnectAsync(page, "Hall 1");
        await page.WaitForTimeoutAsync(3_000);
        var second = await ConnectAsync(page, "Hall 2");

        await page.GotoAsync("/organization/zones");
        var sync = page.GetByRole(AriaRole.Switch, new() { Name = "Écrans synchronisés dans « Défaut »" });
        await Assertions.Expect(sync).ToHaveAttributeAsync("aria-checked", "false");
        await sync.ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("Les écrans de « Défaut » seront synchronisés au prochain « Publier ».");
        await Assertions.Expect(sync).ToHaveAttributeAsync("aria-checked", "true");
        await RunningLinkivi.CaptureAsync(page, "zones-synchronisees");
        await page.GotoAsync("/screens");
        await ScreenTests.PublishScreensAsync(page, "Publié sur 2 écrans.");

        for (var check = 0; check < 3; check++)
        {
            await page.WaitForTimeoutAsync(2_500);
            var (one, two) = (await first.EvaluateAsync<string>(ShownColor), await second.EvaluateAsync<string>(ShownColor));
            if (one != two)
            {
                await page.WaitForTimeoutAsync(400);
                (one, two) = (await first.EvaluateAsync<string>(ShownColor), await second.EvaluateAsync<string>(ShownColor));
            }

            Assert.NotEqual("", one);
            Assert.Equal(one, two);
        }
    }

    [Fact]
    public async Task A_screen_whose_video_arrives_late_joins_it_where_the_others_stand()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/media?import=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Choisir des fichiers").SetInputFilesAsync(
            new FilePayload { Name = "Visite.webm", MimeType = "video/webm", Buffer = await VideoTests.WebmAsync() });
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Importer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("1 fichier importé");
        await page.GotoAsync("/playlists?new=true");
        await dialog.GetByLabel("Nom").FillAsync("Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Vidéo" }).ClickAsync();
        await dialog.Locator(".tile", new() { HasText = "Visite" }).ClickAsync();
        await page.Locator("[data-picker-add]").ClickAsync();
        await Assertions.Expect(page.Locator(".content-row")).ToHaveCountAsync(1);
        await page.GetByRole(AriaRole.Link, new() { Name = "Visite" }).ClickAsync();
        await dialog.GetByLabel("Fin", new() { Exact = true }).FillAsync("0:06");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.Locator(".content-row")).ToContainTextAsync("0:00 → 0:06");
        await page.GotoAsync("/organization/zones");
        await page.GetByRole(AriaRole.Switch, new() { Name = "Écrans synchronisés dans « Défaut »" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("seront synchronisés");

        var first = await ConnectAsync(page, "Hall 1");
        var second = await ConnectAsync(page, "Hall 2", lateMedia: true);

        const string Position = "(() => { const v = document.querySelector('video.layer.visible'); return v && !v.paused ? v.currentTime : -1; })()";
        await Assertions.Expect(second.Locator("video.layer.visible")).ToHaveJSPropertyAsync("paused", false, new() { Timeout = 15_000 });
        var (one, two) = (await first.EvaluateAsync<double>(Position), await second.EvaluateAsync<double>(Position));
        Assert.True(one >= 0 && two >= 0, $"Both screens play: {one} and {two}.");
        var gap = Math.Abs(one - two);
        Assert.True(Math.Min(gap, 6 - gap) < 0.6, $"The screens play the video at {one} s and {two} s.");
    }

    /// <summary>
    /// A player connected to the playlist « Accueil » as the screen <paramref name="name"/>, in the default zone; with
    /// <paramref name="lateMedia"/>, its files take 3 seconds to arrive (a slow network).
    /// </summary>
    private async Task<IPage> ConnectAsync(IPage page, string name, bool lateMedia = false)
    {
        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(640, 360);
        if (lateMedia)
        {
            await player.RouteAsync("**/media/**", async route =>
            {
                if (!route.Request.Url.EndsWith("/link", StringComparison.Ordinal))
                {
                    await Task.Delay(3_000);
                }

                await route.ContinueAsync();
            });
        }

        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await Assertions.Expect(dialog).ToContainTextAsync("Navigateur");
        await dialog.GetByLabel("Nom").FillAsync(name);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync($"« {name} » est connecté.");
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = name, Exact = true }).ClickAsync();
        await AccountJourneys.ChooseAsync(page.GetByRole(AriaRole.Dialog), "Liste diffusée", "Accueil");
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");
        await Assertions.Expect(player.Locator(".layer.visible").First).ToBeVisibleAsync();
        return player;
    }
}
