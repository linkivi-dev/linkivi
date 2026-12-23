using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>
/// Videos (medias.md, rule 11; listes.md, rules 2 and 3), with the fake converter: a video is imported with
/// its progress, added to a playlist for its whole length, cut to an extract played twice with its sound
/// (applications.md, parcours P2) on the images of the video (rule 4 bis), and played by the web player from the start of the extract, again from the
/// copy kept on the device after a reload (players.md, rule 14).
/// The browser of the tests reads no H.264, so the video played here is a WebM made by ffmpeg.
/// </summary>
[Trait("Category", "E2E")]
public class VideoTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task A_video_is_imported_converted_added_to_a_playlist_and_played_by_a_screen()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/media?import=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Choisir des fichiers").SetInputFilesAsync(
        [
            new FilePayload { Name = "Visite des locaux.webm", MimeType = "video/webm", Buffer = await WebmAsync() },
            new FilePayload { Name = "Présentation Horizon.mov", MimeType = "video/quicktime", Buffer = FakeVideo("duration=134.2 wait=6000") },
            new FilePayload { Name = "Façade.jpg", MimeType = "image/jpeg", Buffer = MediaTests.Image(1920, 1080, SKColors.SteelBlue, SKEncodedImageFormat.Jpeg) },
        ]);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Importer" }).ClickAsync();

        var status = page.GetByRole(AriaRole.Status);
        await Assertions.Expect(status).ToContainTextAsync("3 fichiers importés. Les vidéos sont converties");
        await Assertions.Expect(status).ToContainTextAsync("Les vidéos sont converties pour les écrans");
        await Assertions.Expect(status.Locator(".next-step")).ToHaveTextAsync("Étape suivante : créer une liste");
        await status.GetByRole(AriaRole.Button, new() { Name = "Fermer le message" }).ClickAsync();
        await Assertions.Expect(status).ToHaveCountAsync(0);
        var presentation = page.Locator(".media-card", new() { HasText = "Présentation Horizon" });
        await Assertions.Expect(presentation).ToContainTextAsync("Pas encore utilisable · conversion en cours");
        await Assertions.Expect(presentation.Locator("[data-progress-label]")).ToHaveTextAsync(new Regex(@"^Conversion… \d+ %$"));
        await Assertions.Expect(page.Locator(".media-card", new() { HasText = "Visite des locaux" })).ToContainTextAsync("0:13 · 1920 × 1080");
        await RunningLinkivi.CaptureAsync(page, "medias-videos");
        await Assertions.Expect(presentation).ToContainTextAsync("2:15 · 1920 × 1080", new() { Timeout = 15000 });

        await page.GetByText("Filtres", new() { Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Group, new() { Name = "Type" }).GetByRole(AriaRole.Button, new() { Name = "Vidéos" }).ClickAsync();
        await Assertions.Expect(page.Locator(".media-card")).ToHaveCountAsync(2);
        await Assertions.Expect(page.GetByRole(AriaRole.Group, new() { Name = "Type" }).GetByRole(AriaRole.Button, new() { Name = "Vidéos" })).ToHaveAttributeAsync("aria-pressed", "true");
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Retirer le filtre Vidéos" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".count-right")).ToHaveTextAsync("2 sur 3 médias");
        await RunningLinkivi.CaptureAsync(page, "medias-filtres");
        await page.Keyboard.PressAsync("Escape");
        await page.GetByRole(AriaRole.Link, new() { Name = "Ouvrir Visite des locaux" }).ClickAsync();
        await Assertions.Expect(dialog.GetByText("Vidéo MP4 (H.264), son conservé")).ToBeVisibleAsync();
        await Assertions.Expect(dialog.Locator(".video-controls")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "medias-video-fenetre");

        await page.GotoAsync("/playlists?new=true");
        await dialog.GetByLabel("Nom").FillAsync("Visites");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Vidéo" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading)).ToHaveTextAsync("Choisir une vidéo");
        await Assertions.Expect(dialog.Locator(".tile")).ToHaveCountAsync(2);
        await dialog.Locator(".tile", new() { HasText = "Visite des locaux" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-picker-add]")).ToHaveTextAsync("Ajouter cette vidéo");
        await RunningLinkivi.CaptureAsync(page, "listes-ajouter-video");
        await page.Locator("[data-picker-add]").ClickAsync();
        var row = page.Locator(".content-row");
        await Assertions.Expect(row).ToContainTextAsync("Vidéo");
        await Assertions.Expect(row).ToContainTextAsync("0:13");

        await page.GetByRole(AriaRole.Link, new() { Name = "Visite des locaux" }).ClickAsync();
        await Assertions.Expect(dialog.GetByLabel("Durée")).ToHaveCountAsync(0);
        await Assertions.Expect(dialog.Locator(".trim-track.has-film .trim-film:not(.is-loading)")).ToBeVisibleAsync();
        var track = await dialog.Locator(".trim-track").BoundingBoxAsync() ?? throw new InvalidOperationException("No clip bar.");
        await page.Mouse.MoveAsync(track.X + track.Width - 2, track.Y + track.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(track.X + track.Width / 2, track.Y + track.Height / 2, new() { Steps = 5 });
        await Assertions.Expect(dialog.Locator(".trim-tip")).ToHaveTextAsync(new Regex(@"^0:0\d$"));
        await Assertions.Expect(dialog.Locator(".look-moment")).ToHaveTextAsync(new Regex(@"^Fin de l’extrait · 0:0\d$|^Fin de l'extrait · 0:0\d$"));
        Assert.True(await dialog.Locator("video").EvaluateAsync<bool>("v => v.paused"));
        await RunningLinkivi.CaptureAsync(page, "listes-contenu-video-scenes");
        await page.Mouse.UpAsync();
        await Assertions.Expect(dialog.Locator(".trim-tip")).ToBeHiddenAsync();
        var end = await dialog.GetByLabel("Fin", new() { Exact = true }).InputValueAsync();
        await page.Mouse.ClickAsync(track.X + track.Width / 4, track.Y + track.Height / 2);
        await Assertions.Expect(dialog.Locator(".look-moment")).ToBeHiddenAsync();
        await Assertions.Expect(dialog.Locator(".trim-playhead")).ToBeVisibleAsync();
        await Assertions.Expect(dialog.GetByLabel("Début")).ToHaveValueAsync("0:00");
        await Assertions.Expect(dialog.GetByLabel("Fin", new() { Exact = true })).ToHaveValueAsync(end);
        Assert.InRange(await dialog.Locator("video").EvaluateAsync<double>("v => v.currentTime"), 2.5, 4.5);
        await dialog.GetByLabel("Début").FillAsync("0:01");
        await dialog.GetByLabel("Fin", new() { Exact = true }).FillAsync("0:04");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Une fois de plus" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-total]")).ToHaveTextAsync("0:06");
        await dialog.GetByText("Son", new() { Exact = true }).ClickAsync();
        await dialog.GetByLabel("Volume").FillAsync("60");
        await SettingsColumn.ChoicesFillAsync(page);
        await RunningLinkivi.CaptureAsync(page, "listes-contenu-video");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Contenu enregistré.");
        await Assertions.Expect(row).ToContainTextAsync("0:01 → 0:04");
        await Assertions.Expect(row).ToContainTextAsync("× 2");
        await Assertions.Expect(row).ToContainTextAsync("Son 60 %");
        await Assertions.Expect(row).ToContainTextAsync("0:06");

        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Visites");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();

        var shown = player.Locator("video.layer.visible");
        await Assertions.Expect(shown).ToHaveJSPropertyAsync("paused", false);
        await Assertions.Expect(shown).ToHaveJSPropertyAsync("volume", 0.6);
        await Assertions.Expect(shown).ToHaveAttributeAsync("data-start", "1");
        await Assertions.Expect(shown).ToHaveAttributeAsync("data-end", "4");
        Assert.InRange(await shown.EvaluateAsync<double>("v => v.currentTime"), 0.9, 4.5);
        await player.WaitForTimeoutAsync(1000);
        await RunningLinkivi.CaptureAsync(player, "player-video");

        await player.ReloadAsync();
        await Assertions.Expect(player.GetByRole(AriaRole.Status)).ToHaveTextAsync("Lecture de la copie gardée sur l'appareil");
        await Assertions.Expect(player.Locator("video.layer.visible")).ToHaveJSPropertyAsync("paused", false);
        await RunningLinkivi.CaptureAsync(player, "player-copie-locale");
        await Assertions.Expect(player.GetByRole(AriaRole.Status)).ToBeHiddenAsync(new() { Timeout = 8000 });
    }

    /// <summary>The start of an MP4 followed by what the fake converter reads.</summary>
    internal static byte[] FakeVideo(string description) =>
        [0, 0, 0, 0x14, .. "ftypqt  "u8.ToArray(), 0, 0, 2, 0, .. System.Text.Encoding.ASCII.GetBytes(" fake-video " + description + " ")];

    /// <summary>Eight seconds of a test picture in WebM (VP9), which the fake converter keeps as it is.</summary>
    internal static async Task<byte[]> WebmAsync()
    {
        var path = Path.Combine(Path.GetTempPath(), $"linkivi-{Guid.NewGuid():N}.webm");
        var start = new ProcessStartInfo("ffmpeg") { RedirectStandardError = true };
        foreach (var argument in (string[])["-v", "error", "-y", "-f", "lavfi", "-i", "testsrc2=size=640x360:rate=25", "-t", "8",
            "-c:v", "libvpx-vp9", "-deadline", "realtime", "-cpu-used", "8", path])
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var errors = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        Assert.True(process.ExitCode == 0, errors);
        try
        {
            return await File.ReadAllBytesAsync(path);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
