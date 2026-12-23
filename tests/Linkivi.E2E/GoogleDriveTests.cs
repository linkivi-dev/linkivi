using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// Google Drive (applications.md, rules 130 to 130 quater): installed from the Store, several files picked together in the fake Google, ordered and
/// unticked in their window, one more added, then played by a screen.
/// </summary>
[Trait("Category", "E2E")]
[Collection(IntegrationJourneys.Collection)]
public class GoogleDriveTests(RunningLinkivi linkivi)
{
    private const string Loaded = "[...document.querySelectorAll('.modal img')].every(image => image.complete && image.naturalWidth > 0)";

    [Fact]
    public async Task Files_are_picked_together_arranged_in_their_window_and_played_by_the_screen()
    {
        await IntegrationJourneys.PlugAsync(linkivi, "google", "Google");
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var dialog = page.GetByRole(AriaRole.Dialog);
        await page.GotoAsync("/settings/apps?add=true&app=GoogleDrive");
        await Assertions.Expect(dialog.Locator(".store-page")).ToContainTextAsync("Compte Google");
        await RunningLinkivi.CaptureAsync(page, "drive-store");
        await dialog.Locator(".store-page-head").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Continuer avec Google" }).ClickAsync();
        await page.Locator("#fake-allow").ClickAsync();
        await Assertions.Expect(page.Locator("[data-google-account]")).ToContainTextAsync("affichage@horizon-sa.example");
        await page.GotoAsync("/playlists?new=true");
        await dialog.GetByLabel("Nom").FillAsync("Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();

        await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Google Drive" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-google-state=empty]")).ToContainTextAsync("Aucun fichier choisi");
        await PickAsync(page, "Façade.jpg", "Hall.png", "Visite des locaux.mp4", "Plan d’accès.pdf", "Équipe.jpg");
        await Assertions.Expect(page.Locator(".picker-count")).ToHaveTextAsync("5 fichiers");
        await Assertions.Expect(dialog.Locator("[data-picker-chosen]")).ToHaveTextAsync("Fichiers choisis : 5");
        await page.WaitForFunctionAsync(Loaded);
        await RunningLinkivi.CaptureAsync(page, "drive-ajouter");
        await dialog.Locator("button[form=add-google]").ClickAsync();

        var row = page.Locator(".content-row", new() { HasText = "Google Drive" });
        await Assertions.Expect(row).ToContainTextAsync("Repris de Google le", new() { Timeout = 60_000 });
        await Assertions.Expect(row).ToContainTextAsync("5 fichiers");
        await Assertions.Expect(row).ToContainTextAsync("10 s chacun");
        await row.Locator("a.content-open").ClickAsync();
        await Assertions.Expect(dialog.Locator(".drive-files li")).ToHaveCountAsync(5);
        await Assertions.Expect(dialog.Locator(".drive-files")).ToContainTextAsync("PDF · 2 pages");
        await Assertions.Expect(dialog.Locator("[data-total]")).ToHaveTextAsync("1:03");
        await page.WaitForFunctionAsync(Loaded);
        await SettingsColumn.ChoicesFillAsync(page);
        await RunningLinkivi.CaptureAsync(page, "drive-fenetre");

        var strip = dialog.Locator("[data-drive-strip] > li");
        await strip.Nth(1).GetByRole(AriaRole.Checkbox).UncheckAsync();
        await Assertions.Expect(dialog.Locator("[data-total]")).ToHaveTextAsync("0:53");
        await strip.Nth(4).DragToAsync(strip.Nth(0), new() { TargetPosition = new() { X = 5, Y = 20 } });
        await Assertions.Expect(strip.Nth(0)).ToContainTextAsync("Équipe.jpg");
        await Assertions.Expect(dialog.Locator(".drive-files li").First).ToContainTextAsync("Équipe.jpg");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Retirer Plan d’accès.pdf" }).ClickAsync();
        await Assertions.Expect(strip).ToHaveCountAsync(4);
        await Assertions.Expect(dialog.Locator("[data-total]")).ToHaveTextAsync("0:33");
        await strip.Nth(3).Locator("[data-go]").ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-stage-label]")).ToHaveTextAsync("· 4 sur 4");
        await dialog.Locator("[data-transition-field]").GetByText("Rapide", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-stage-label]")).ToHaveTextAsync("· 1 sur 4");
        await strip.Last.GetByRole(AriaRole.Button).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-stage-label]")).ToHaveTextAsync("· 4 sur 4");
        await dialog.GetByText("Son des vidéos", new() { Exact = true }).ClickAsync();
        await page.WaitForFunctionAsync(Loaded);
        await RunningLinkivi.CaptureAsync(page, "drive-fenetre-modifiee");

        await dialog.GetByRole(AriaRole.Button, new() { Name = "Ajouter depuis Google Drive…" }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".tile")).ToHaveCountAsync(1);
        await PickAsync(page, "Terrasse.jpg");
        await Assertions.Expect(dialog.Locator("[data-picker-chosen]")).ToHaveTextAsync("Fichiers choisis : 1");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Ajouter ces fichiers" }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".drive-files li")).ToHaveCountAsync(5);
        await Assertions.Expect(dialog.Locator(".drive-files li").Last).ToContainTextAsync("Terrasse.jpg");
        await dialog.Locator("a.modal-close").ClickAsync();
        await Assertions.Expect(row.Locator("[data-canva-progress]")).ToHaveCountAsync(0, new() { Timeout = 30_000 });
        await row.Locator("a.content-open").ClickAsync();
        await dialog.Locator("[data-google-update]").ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-google-current]")).ToHaveTextAsync("Aucun fichier n’a changé dans Google Drive.");
        await dialog.GetByLabel("Nom dans la liste").FillAsync("Le Siège en images");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.Locator(".content-row")).ToContainTextAsync("Le Siège en images");
        await Assertions.Expect(page.Locator(".content-row")).ToContainTextAsync("4 fichiers");
        await RunningLinkivi.CaptureAsync(page, "drive-dans-la-liste");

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
        await Assertions.Expect(player.Locator(".boot-screen")).ToHaveCountAsync(0, new() { Timeout = 30_000 });
        await player.WaitForFunctionAsync("[...document.querySelectorAll('img')].some(image => image.complete && image.naturalWidth === 1600)", null, new() { Timeout = 30_000 });
        await RunningLinkivi.CaptureAsync(player, "drive-player");
    }

    private static async Task PickAsync(IPage page, params string[] files)
    {
        await page.Locator("[data-google-pick=recent]").ClickAsync();
        var google = page.Locator("dialog.picker-dialog");
        foreach (var file in files)
        {
            await google.GetByLabel(file).CheckAsync();
        }

        await google.GetByRole(AriaRole.Button).Last.ClickAsync();
        await Assertions.Expect(google).ToHaveCountAsync(0);
    }
}
