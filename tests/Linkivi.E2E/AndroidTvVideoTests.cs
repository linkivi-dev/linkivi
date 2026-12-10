using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// Players.md, rule 23 bis: a video the device refuses from the app's disk is played through the network instead, and the app is told
/// so that its hidden settings show it.
/// </summary>
[Trait("Category", "E2E")]
public class AndroidTvVideoTests(RunningLinkivi linkivi)
{
    /// <summary>A fake of the app's bridge whose kept files the device cannot read.</summary>
    private const string BrokenDisk = """
        (() => {
          window.__shell = { problems: [] };
          window.LinkiviNative = {
            shell: () => JSON.stringify({ type: "androidtv", version: "9.9" }),
            keep: () => undefined,
            file: () => "/player/kept/0000000000000000000000000000000000000000000000000000000000000000",
            share: () => 1,
            report: () => undefined,
            forget: () => undefined,
            problem: (text) => window.__shell.problems.push(text),
          };
        })();
        """;

    [Fact]
    public async Task A_video_refused_from_the_disk_of_the_app_is_played_through_the_network()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/media?import=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Choisir des fichiers").SetInputFilesAsync(
            new FilePayload { Name = "Visite des locaux.webm", MimeType = "video/webm", Buffer = await VideoTests.WebmAsync() });
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Importer" }).ClickAsync();
        await Assertions.Expect(page.Locator(".media-card", new() { HasText = "Visite des locaux" })).ToContainTextAsync("0:13", new() { Timeout = 15000 });

        await page.GotoAsync("/playlists?new=true");
        await dialog.GetByLabel("Nom").FillAsync("Visites");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Vidéo" }).ClickAsync();
        await dialog.Locator(".tile", new() { HasText = "Visite des locaux" }).ClickAsync();
        await page.Locator("[data-picker-add]").ClickAsync();
        await Assertions.Expect(page.Locator(".content-row")).ToContainTextAsync("Vidéo");

        var player = await linkivi.NewPageAsync("fr-CH");
        await player.AddInitScriptAsync(BrokenDisk);
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await dialog.GetByLabel("Nom").FillAsync("Hall");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Hall", Exact = true }).ClickAsync();
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Visites");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");

        var shown = player.Locator("video.layer.visible");
        await Assertions.Expect(shown).ToHaveJSPropertyAsync("paused", false, new() { Timeout = 20000 });
        Assert.StartsWith("blob:", await shown.EvaluateAsync<string>("v => v.src"), StringComparison.Ordinal);
        var problems = await player.EvaluateAsync<JsonElement>("window.__shell.problems");
        Assert.Contains("(disk)", problems[0].GetString(), StringComparison.Ordinal);
    }
}
