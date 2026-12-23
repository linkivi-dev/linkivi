using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>
/// The limits of the offers (medias.md, rules 10 to 10 quater; facturation.md, rules 19 to 25): a video too long or too heavy is refused in the
/// browser before anything is sent, the other files leave; from 80 % the page Médias proposes storage, which the owner buys; the team sets the limits.
/// </summary>
[Trait("Category", "E2E")]
public class OfferLimitTests(RunningLinkivi linkivi)
{
    private const long Gigabyte = 1024L * 1024 * 1024;

    [Fact]
    public async Task During_the_trial_a_video_over_the_limits_is_refused_before_it_is_sent_and_the_other_files_are_imported()
    {
        var folder = Directory.CreateTempSubdirectory("linkivi-limits-").FullName;
        try
        {
            var (heavy, longer, picture) = (Path.Combine(folder, "Tournage 4K.mp4"), Path.Combine(folder, "Visite du site.webm"), Path.Combine(folder, "Entree.jpg"));
            await using (var file = File.Create(heavy))
            {
                file.SetLength(780L * 1024 * 1024);
            }

            await LongVideoAsync(longer);
            await File.WriteAllBytesAsync(picture, MediaTests.Image(1200, 800, SKColors.SteelBlue, SKEncodedImageFormat.Jpeg), TestContext.Current.CancellationToken);
            var page = await linkivi.NewPageAsync("fr-CH");
            await page.SetViewportSizeAsync(1280, 900);
            var email = AccountJourneys.NewEmail();
            await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, email);
            await linkivi.GiveFreeAsync(email, TimeSpan.FromDays(5));

            await page.GotoAsync("/media?import=true");
            var dialog = page.GetByRole(AriaRole.Dialog);
            await dialog.GetByLabel("Choisir des fichiers").SetInputFilesAsync(longer);
            await Assertions.Expect(dialog.Locator(".import-file.refused .why")).ToHaveTextAsync("Trop longue : 5 minutes au plus par vidéo pendant l'essai.");
            await Assertions.Expect(dialog.GetByText("« Visite du site » passe avec Essentiel ou Pro")).ToBeVisibleAsync();
            await Assertions.Expect(dialog.Locator("[data-import-submit]")).ToBeDisabledAsync();
            await RunningLinkivi.CaptureAsync(page, "limites-trop-longue");

            await dialog.GetByLabel("Choisir des fichiers").SetInputFilesAsync([heavy, picture]);
            await Assertions.Expect(dialog.Locator(".import-file")).ToHaveCountAsync(2);
            await Assertions.Expect(dialog.Locator(".import-file.refused")).ToContainTextAsync("780 Mo");
            await Assertions.Expect(dialog.Locator(".import-file.refused .why")).ToHaveTextAsync("Trop lourde : 500 Mo au plus par vidéo pendant l'essai.");
            await Assertions.Expect(dialog.GetByText("« Tournage 4K » passe avec Pro")).ToBeVisibleAsync();
            await Assertions.Expect(dialog.Locator(".limit-step.fits:visible")).ToHaveCountAsync(1);
            await RunningLinkivi.CaptureAsync(page, "limites-trop-lourde");
            await page.SetViewportSizeAsync(375, 812);
            await RunningLinkivi.AssertFitsAPhoneAsync(page);
            await RunningLinkivi.CaptureAsync(page, "limites-trop-lourde-mobile");
            await page.SetViewportSizeAsync(1280, 900);
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Importer l'autre" }).ClickAsync();
            await Assertions.Expect(page.Locator(".alert-success")).ToContainTextAsync("1 fichier importé.");
            await Assertions.Expect(page.Locator(".media-card")).ToHaveCountAsync(1);

            await ScreenTests.CreatePlaylistAsync(page, "Accueil");
            await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Vidéo" }).ClickAsync();
            await page.WaitForLoadStateAsync(LoadState.DOMContentLoaded);
            await page.Locator("[data-picker-import]").SetInputFilesAsync(heavy);
            await Assertions.Expect(page.Locator("[data-picker-refused]")).ToContainTextAsync("« Tournage 4K » pèse 780 Mo : 500 Mo au plus par vidéo pendant l'essai. Choisir une offre");
            await RunningLinkivi.CaptureAsync(page, "limites-liste");
            await page.Locator("[data-picker-refused] a").ClickAsync();
            await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organization/offer\\?choose=1$"));
            await Assertions.Expect(page.Locator("[data-buy-offer]")).ToBeVisibleAsync();
            await RunningLinkivi.CaptureAsync(page, "limites-choisir-offre");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task At_80_percent_the_owner_buys_storage_removes_it_and_the_team_sets_the_limits_and_gives_some()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1280, 900);
        var email = AccountJourneys.NewEmail();
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, email);
        await PlaylistTests.ImportAsync(page, ("Façade.jpg", SKColors.SteelBlue));
        await page.GotoAsync("/organization/offer?choose=1");
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = "Continuer vers le paiement" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "S'abonner" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-offer-done]")).ToContainTextAsync("Votre offre Essentiel est active.");

        await linkivi.FillLibraryAsync(email, (long)(17.2 * Gigabyte));
        await page.GotoAsync("/media");
        await Assertions.Expect(page.Locator(".storage-gauge")).ToContainTextAsync("Il reste 2,8 Go sur 20 Go");
        await RunningLinkivi.CaptureAsync(page, "limites-jauge");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await RunningLinkivi.CaptureAsync(page, "limites-jauge-sombre");
        await page.SetViewportSizeAsync(375, 812);
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "limites-jauge-mobile");
        await page.SetViewportSizeAsync(1280, 900);
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await linkivi.FillLibraryAsync(email, 20 * Gigabyte);
        await page.GotoAsync("/media?import=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(dialog).ToContainTextAsync("Votre bibliothèque est pleine");
        await RunningLinkivi.CaptureAsync(page, "limites-pleine");

        await dialog.GetByRole(AriaRole.Link, new() { Name = "Ajouter du stockage" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organization/offer\\?storage=1$"));
        await Assertions.Expect(dialog.Locator("[data-storage-total]")).ToContainTextAsync("70 Go");
        await RunningLinkivi.CaptureAsync(page, "stockage-ajouter");
        await page.SetViewportSizeAsync(375, 812);
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "stockage-ajouter-mobile");
        await page.SetViewportSizeAsync(1280, 900);
        await dialog.Locator("[data-storage-submit]").ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("done=StorageAdded"));
        await Assertions.Expect(page.Locator("main")).ToContainTextAsync("70 Go");
        await RunningLinkivi.CaptureAsync(page, "stockage-offre");
        await page.GotoAsync("/media");
        await Assertions.Expect(page.Locator(".storage-gauge")).ToHaveCountAsync(0);

        await page.GotoAsync("/organization/offer?storage=1");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Moins de stockage" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-storage-submit]")).ToContainTextAsync("Retirer 50 Go");
        await RunningLinkivi.CaptureAsync(page, "stockage-retirer");
        await dialog.Locator("[data-storage-submit]").ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("done=StorageReduced"));
        await RunningLinkivi.CaptureAsync(page, "stockage-retrait-prevu");

        var team = await linkivi.NewPageAsync("fr-CH");
        await team.SetViewportSizeAsync(1280, 900);
        await AccountJourneys.SignInAsync(team, RunningLinkivi.TeamEmail, AccountJourneys.Password);
        await team.GotoAsync("/console/offers");
        await RunningLinkivi.CaptureAsync(team, "console-limites");
        await team.Locator("input[name='Input.EssentialLimits.Minutes']").FillAsync("20");
        await team.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToHaveTextAsync("Prix et limites enregistrés.");
        await page.GotoAsync("/media?import=true");
        await Assertions.Expect(dialog).ToContainTextAsync("500 Mo et 20 minutes au plus");
        await team.Locator("input[name='Input.EssentialLimits.Minutes']").FillAsync("15");
        await team.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToHaveTextAsync("Prix et limites enregistrés.");
    }

    /// <summary>Six minutes that the browser of the tests reads.</summary>
    private static async Task LongVideoAsync(string path)
    {
        using var process = Process.Start(new ProcessStartInfo("ffmpeg",
            ["-v", "error", "-y", "-f", "lavfi", "-i", "color=c=teal:size=160x90:rate=1", "-t", "360", "-c:v", "libvpx", "-deadline", "realtime", "-cpu-used", "8", path]))!;
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, process.ExitCode);
    }
}
