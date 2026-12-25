using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>
/// Parcours of the Diaporama applications (applications.md, rules 33 to 43 and 40 bis): choose several media, set the slideshow and each media
/// like the Image or Video application, see it play in the player.
/// </summary>
[Trait("Category", "E2E")]
public class SlideshowTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task Images_chosen_in_order_become_a_slideshow_that_the_player_plays_one_after_the_other()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Façade.jpg", SKColors.SteelBlue), ("Hall.jpg", SKColors.DarkOrange), ("Salle.jpg", SKColors.SeaGreen));
        await page.GotoAsync("/playlists?new=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Nom").FillAsync("Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Diaporama d’images" }).ClickAsync();
        foreach (var name in new[] { "Salle", "Façade", "Hall" })
        {
            await dialog.Locator(".tile", new() { HasText = name }).ClickAsync();
        }

        await Assertions.Expect(dialog.Locator(".tile", new() { HasText = "Salle" }).Locator(".check")).ToHaveAttributeAsync("data-n", "1");
        await Assertions.Expect(dialog.Locator(".picker-foot-note")).ToContainTextAsync("3 sélectionnées");
        await RunningLinkivi.CaptureAsync(page, "diaporama-choix");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer le diaporama" }).ClickAsync();
        var row = page.Locator(".content-row");
        await Assertions.Expect(row).ToContainTextAsync("3 images");

        await row.GetByRole(AriaRole.Link).First.ClickAsync();
        var chips = dialog.Locator(".slide-chip[data-id]");
        await Assertions.Expect(chips).ToHaveCountAsync(3);
        await Assertions.Expect(chips.First).ToContainTextAsync("Salle");
        await chips.First.DragToAsync(chips.Nth(1), new() { TargetPosition = new() { X = 90, Y = 20 } });
        await Assertions.Expect(chips.First).ToContainTextAsync("Façade");
        await dialog.GetByLabel("Durée par image").FillAsync("0:03");
        await TransitionPlaysInThePreviewAsync(page, dialog);
        await Assertions.Expect(dialog.Locator(".slide-all [data-total]")).ToHaveTextAsync("0:09");

        await chips.Filter(new() { HasText = "Hall" }).GetByRole(AriaRole.Button).ClickAsync();
        var hall = dialog.Locator(".slide-panel:not([hidden])");
        await Assertions.Expect(hall).ToContainTextAsync("Image 3 sur 3");
        await Assertions.Expect(hall.GetByLabel("Durée")).ToHaveValueAsync("0:03");
        await hall.GetByLabel("Durée").FillAsync("0:06");
        await Assertions.Expect(hall.Locator("[data-own='seconds'] .own-mark")).ToBeVisibleAsync();
        await Assertions.Expect(chips.Filter(new() { HasText = "Hall" })).ToHaveClassAsync(new Regex("has-own"));
        await Assertions.Expect(dialog.Locator(".slide-all [data-total]")).ToHaveTextAsync("0:12");
        await hall.GetByText("Zoom arrière", new() { Exact = true }).ClickAsync();
        await hall.Locator("[data-own='motion']").GetByRole(AriaRole.Button, new() { Name = "Rétablir" }).ClickAsync();
        await Assertions.Expect(hall.Locator("[data-own='motion'] .own-same")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "diaporama-element");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Tout le diaporama" }).First.ClickAsync();
        await SettingsColumn.ChoicesFillAsync(page);
        await RunningLinkivi.CaptureAsync(page, "diaporama-fenetre");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Contenu enregistré.");
        await Assertions.Expect(row).ToContainTextAsync("Réglages par élément");
        await Assertions.Expect(row).ToContainTextAsync("0:12");

        await row.GetByRole(AriaRole.Link).First.ClickAsync();
        await Assertions.Expect(chips.Last).ToHaveClassAsync(new Regex("has-own"));
        await chips.Last.GetByRole(AriaRole.Button).ClickAsync();
        await Assertions.Expect(dialog.Locator(".slide-panel:not([hidden]) [data-own='seconds'] .own-mark")).ToBeVisibleAsync();
        await Assertions.Expect(dialog.Locator(".slide-panel:not([hidden]) [data-own='motion'] .own-same")).ToBeVisibleAsync();
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Annuler" }).ClickAsync();

        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();

        var shown = player.Locator("img.layer.visible");
        await Assertions.Expect(shown).ToHaveCountAsync(1);
        await Assertions.Expect(player.Locator(".stage[data-transition='slide']")).ToHaveAttributeAsync("style", new Regex("--transition: ?1200ms"));
        var first = await shown.GetAttributeAsync("src");
        await Assertions.Expect(player.Locator("img.layer.visible")).Not.ToHaveAttributeAsync("src", first!, new() { Timeout = 10_000 });
        await RunningLinkivi.CaptureAsync(player, "diaporama-player");
    }

    [Fact]
    public async Task Videos_chosen_in_order_become_a_slideshow_with_an_extract_for_each()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/media?import=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Choisir des fichiers").SetInputFilesAsync(
        [
            new FilePayload { Name = "Visite.mp4", MimeType = "video/mp4", Buffer = VideoTests.FakeVideo("duration=20") },
            new FilePayload { Name = "Hall.mp4", MimeType = "video/mp4", Buffer = VideoTests.FakeVideo("duration=30") },
        ]);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Importer" }).ClickAsync();
        await Assertions.Expect(page.Locator(".media-card", new() { HasText = "Visite" })).ToContainTextAsync("0:20 · ", new() { Timeout = 20_000 });
        await Assertions.Expect(page.Locator(".media-card", new() { HasText = "Hall" })).ToContainTextAsync("0:30 · ", new() { Timeout = 20_000 });
        await page.GotoAsync("/playlists?new=true");
        await dialog.GetByLabel("Nom").FillAsync("Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Diaporama de vidéos" }).ClickAsync();
        await dialog.Locator(".tile", new() { HasText = "Hall" }).ClickAsync();
        await dialog.Locator(".tile", new() { HasText = "Visite" }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".picker-foot-note")).ToContainTextAsync("2 sélectionnées · 0:50");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer le diaporama" }).ClickAsync();
        var row = page.Locator(".content-row");
        await Assertions.Expect(row).ToContainTextAsync("2 vidéos");
        await Assertions.Expect(row).ToContainTextAsync("0:50");

        await row.GetByRole(AriaRole.Link).First.ClickAsync();
        var chips = dialog.Locator(".slide-chip[data-id]");
        await Assertions.Expect(chips.First).ToContainTextAsync("Hall");
        await dialog.GetByText("Fondu au noir", new() { Exact = true }).ClickAsync();
        await chips.Last.GetByRole(AriaRole.Button).ClickAsync();
        var visite = dialog.Locator(".slide-panel:not([hidden])");
        await Assertions.Expect(visite).ToContainTextAsync("Vidéo 2 sur 2");
        await visite.GetByLabel("Début").FillAsync("0:05");
        await visite.GetByLabel("Fin").FillAsync("0:15");
        await visite.GetByLabel("Lire").FillAsync("2");
        await Assertions.Expect(visite.Locator("[data-total]")).ToHaveTextAsync("0:20");
        await visite.Locator(".switch", new() { HasText = "Son" }).ClickAsync();
        await Assertions.Expect(visite.Locator("[data-own='sound'] .own-mark")).ToBeVisibleAsync();
        await Assertions.Expect(dialog.Locator(".slide-all [data-total]")).ToHaveTextAsync("0:50");
        await RunningLinkivi.CaptureAsync(page, "diaporama-videos-element");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Contenu enregistré.");
        await Assertions.Expect(row).ToContainTextAsync("0:50");
        await Assertions.Expect(row).ToContainTextAsync("Fondu au noir");
        await Assertions.Expect(row).ToContainTextAsync("Réglages par élément");
    }

    /// <summary>Counts how often a video on the screen goes back towards its start, and the videos shown.</summary>
    private const string WatchVideos = """
        (() => {
          window.restarts = 0;
          window.videosShown = 0;
          let video = null;
          let source = null;
          let at = 0;
          const watch = () => {
            const shown = document.querySelector("video.layer.visible");
            if (shown && (shown !== video || shown.src !== source)) {
              video = shown;
              source = shown.src;
              window.videosShown++;
            } else if (shown && shown.currentTime < at - 0.5) {
              window.restarts++;
            }
            at = shown ? shown.currentTime : 0;
            requestAnimationFrame(watch);
          };
          watch();
        })()
        """;

    /// <summary>A device that decodes one video at a time, as a Raspberry Pi may: a video waits to load until the others are emptied.</summary>
    private const string OneDecoder = """
        (() => {
          const own = Object.getOwnPropertyDescriptor(HTMLMediaElement.prototype, "src");
          Object.defineProperty(HTMLMediaElement.prototype, "src", {
            get: own.get,
            set(source) {
              const load = () => {
                if ([...document.querySelectorAll("video")].some((other) => other !== this && other.getAttribute("src"))) setTimeout(load, 20);
                else own.set.call(this, source);
              };
              load();
            },
          });
        })()
        """;

    /// <summary>Counts the videos that go dark by steps, and those emptied, or under another content, while they are still seen.</summary>
    private const string WatchFades = """
        (() => {
          window.fadedOut = 0;
          window.cut = 0;
          const before = new Map();
          const watch = () => {
            const other = [...document.querySelectorAll("img.layer")].some((image) => Number(getComputedStyle(image).opacity) > 0.05);
            document.querySelectorAll("video.layer").forEach((video) => {
              const now = { opacity: Number(getComputedStyle(video).opacity), full: !!video.getAttribute("src"), steps: 0 };
              const last = before.get(video) ?? now;
              const leaving = now.opacity < last.opacity;
              now.steps = leaving ? last.steps + 1 : now.opacity > last.opacity ? 0 : last.steps;
              if (last.full && !now.full && last.opacity > 0.05) window.cut++;
              if (other && now.opacity > 0.05) window.cut++;
              if (leaving && now.opacity === 0 && now.steps > 2) window.fadedOut++;
              before.set(video, now);
            });
            requestAnimationFrame(watch);
          };
          watch();
        })()
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_video_at_its_end_gives_way_to_the_next_one_without_starting_again(bool throughBlack)
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/media?import=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        // Eight seconds of picture that the fake converter counts for 13: the content lasts longer than its video.
        var video = await VideoTests.WebmAsync();
        await dialog.GetByLabel("Choisir des fichiers").SetInputFilesAsync(
        [
            new FilePayload { Name = "Visite.webm", MimeType = "video/webm", Buffer = video },
            new FilePayload { Name = "Hall.webm", MimeType = "video/webm", Buffer = video },
            new FilePayload { Name = "Façade.jpg", MimeType = "image/jpeg", Buffer = MediaTests.Image(1920, 1080, SKColors.SteelBlue, SKEncodedImageFormat.Jpeg) },
        ]);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Importer" }).ClickAsync();
        await Assertions.Expect(page.Locator(".media-card", new() { HasText = "Visite" })).ToContainTextAsync("0:13 · ", new() { Timeout = 20_000 });
        await Assertions.Expect(page.Locator(".media-card", new() { HasText = "Hall" })).ToContainTextAsync("0:13 · ", new() { Timeout = 20_000 });
        await page.GotoAsync("/playlists?new=true");
        await dialog.GetByLabel("Nom").FillAsync("Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Diaporama de vidéos" }).ClickAsync();
        await dialog.Locator(".tile", new() { HasText = "Visite" }).ClickAsync();
        await dialog.Locator(".tile", new() { HasText = "Hall" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer le diaporama" }).ClickAsync();
        await Assertions.Expect(page.Locator(".content-row")).ToContainTextAsync("2 vidéos");
        var player = await linkivi.NewPageAsync("fr-CH");
        if (throughBlack)
        {
            await page.Locator(".content-row").GetByRole(AriaRole.Link).First.ClickAsync();
            await dialog.GetByText("Fondu au noir", new() { Exact = true }).ClickAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
            await Assertions.Expect(page.Locator(".content-row")).ToContainTextAsync("Fondu au noir");
            // An image after the slideshow: its last video goes out through black too.
            await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Image" }).ClickAsync();
            await dialog.Locator(".tile").First.DblClickAsync();
            await Assertions.Expect(page.Locator(".content-row")).ToHaveCountAsync(2);
            await player.AddInitScriptAsync(OneDecoder);
        }

        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(player.Locator("video.layer.visible")).ToHaveCountAsync(1);
        await player.EvaluateAsync(WatchVideos);
        await player.EvaluateAsync(WatchFades);

        await player.WaitForFunctionAsync("() => window.videosShown >= 3", null, new() { Timeout = 40_000 });
        Assert.Equal(0, await player.EvaluateAsync<int>("() => window.restarts"));
        if (throughBlack)
        {
            Assert.Equal(2, await player.EvaluateAsync<int>("() => window.fadedOut"));
            Assert.Equal(0, await player.EvaluateAsync<int>("() => window.cut"));
        }
    }

    /// <summary>Rules 39 to 39 ter: the speed goes with the transition, and each choice plays the next image in the preview; « Glisser » and « Lent » at the end.</summary>
    private static async Task TransitionPlaysInThePreviewAsync(IPage page, ILocator dialog)
    {
        var field = dialog.Locator("[data-transition-field]");
        var again = dialog.GetByRole(AriaRole.Button, new() { Name = "Revoir la transition" });
        var speed = field.Locator(".speed-line");
        await field.GetByText("Aucune", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(speed).ToBeHiddenAsync();
        await Assertions.Expect(again).ToBeDisabledAsync();
        await field.GetByText("Glisser", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(speed).ToBeVisibleAsync();

        var position = dialog.Locator("[data-slide-position]");
        await speed.GetByText("Lent", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".transition-picture")).ToHaveCountAsync(2);
        await RunningLinkivi.CaptureAsync(page, "transition-apercu");
        await Assertions.Expect(dialog.Locator(".transition-cover")).ToHaveCountAsync(0);
        var before = await position.InnerTextAsync();
        await again.ClickAsync();
        await Assertions.Expect(position).Not.ToHaveTextAsync(before);
        await Assertions.Expect(dialog.Locator(".transition-cover")).ToHaveCountAsync(0);
    }
}
