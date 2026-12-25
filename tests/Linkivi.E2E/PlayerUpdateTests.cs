using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// Parcours P9 of ecrans.md: the players of an account in Essentiel updated from Réglages, one after the other. The devices are the web player with a
/// fake of the Android app's bridge (players.md, rules 48 and 49).
/// </summary>
[Trait("Category", "E2E")]
public class PlayerUpdateTests(RunningLinkivi linkivi)
{
    /// <summary>The app installs what the server offers, 1.0.1042; the test says each step with <c>window.__state</c> and <c>window.__installed</c>.</summary>
    private static string Shell(string system, string update) => $$"""
        (() => {
          let state = "";
          const version = () => localStorage.getItem("version") ?? "1.0.12";
          window.LinkiviNative = {
            shell: () => JSON.stringify({ type: "androidtv", version: version(), system: "{{system}}", update: "{{update}}" }),
            keep: () => undefined,
            file: () => "",
            share: () => 0,
            report: () => undefined,
            forget: () => undefined,
            update: () => { state = "downloading:0"; },
            updated: () => state,
          };
          window.__state = (said) => { state = said; };
          window.__installed = () => { localStorage.setItem("version", "1.0.1042"); location.reload(); };
        })();
        """;

    [Fact]
    public async Task P9_players_are_updated_one_after_the_other_from_the_settings()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 1000);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var first = await ConnectedAsync(page, "Accueil 1", "Android 14", "auto");
        var second = await ConnectedAsync(page, "Accueil 2", "Android 13", "auto");
        var old = await ConnectedAsync(page, "Accueil 3", "Android 9", "confirm");
        var dialog = page.GetByRole(AriaRole.Dialog);

        // The mark of the side menu leads to the tab.
        var settings = page.Locator(".nav-bottom").GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^Réglages") });
        await CountedAsync(page, settings, "3");
        await settings.ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/settings/updates$"));
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "3 players à mettre à jour" })).ToBeVisibleAsync();
        await Assertions.Expect(Row(page, "Accueil 3")).ToContainTextAsync("Quelqu’un doit toucher « Installer » sur l’appareil.");
        await RunningLinkivi.CaptureAsync(page, "maj-players-onglet");

        // What the version brings, in a window.
        await page.GetByRole(AriaRole.Link, new() { Name = "Voir les nouveautés" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex("^Version 1\\.0\\.480") })).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "maj-players-nouveautes");
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Fermer" }).ClickAsync();
        await Assertions.Expect(dialog).ToHaveCountAsync(0);

        // The old Android stays out until ticked; the two others go, the second after the first.
        await page.GetByRole(AriaRole.Link, new() { Name = "Tout mettre à jour (2)" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Checkbox)).Not.ToBeCheckedAsync();
        await RunningLinkivi.CaptureAsync(page, "maj-players-tout");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Mettre à jour", Exact = true }).ClickAsync();
        var tray = page.Locator(".update-tray");
        await Assertions.Expect(tray).ToContainTextAsync("Mise à jour de 2 players");
        await StateAsync(first, "downloading:42");
        await Assertions.Expect(Row(page, "Accueil 1")).ToContainTextAsync("Téléchargement 42 %");
        await Assertions.Expect(Row(page, "Accueil 2")).ToContainTextAsync("En attente");
        await RunningLinkivi.CaptureAsync(page, "maj-players-en-cours");
        await StateAsync(first, "installing");
        await Assertions.Expect(Row(page, "Accueil 1")).ToContainTextAsync("Installation");
        await first.EvaluateAsync("window.__installed()");
        await Assertions.Expect(Row(page, "Accueil 1")).ToHaveAttributeAsync("data-line", "Current", new() { Timeout = 20_000 });

        // The second one fails: it says so and can be tried again.
        await Assertions.Expect(Row(page, "Accueil 2")).ToHaveAttributeAsync("data-line", "Downloading", new() { Timeout = 20_000 });
        await StateAsync(second, "failed:download");
        await Assertions.Expect(Row(page, "Accueil 2")).ToContainTextAsync("Téléchargement interrompu.");
        await Assertions.Expect(tray).ToContainTextAsync("1 player à jour");
        await RunningLinkivi.CaptureAsync(page, "maj-players-echec");
        await tray.GetByRole(AriaRole.Button, new() { Name = "Fermer" }).ClickAsync();
        await Assertions.Expect(tray).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Button, new() { Name = "Réessayer : Accueil 2" }).ClickAsync();
        await Assertions.Expect(Row(page, "Accueil 2")).ToHaveAttributeAsync("data-line", "Downloading");
        await second.EvaluateAsync("window.__installed()");
        await Assertions.Expect(Row(page, "Accueil 2")).ToHaveAttributeAsync("data-line", "Current", new() { Timeout = 20_000 });

        // Android 9 asks first, then waits for someone in front of the screen.
        await page.GetByRole(AriaRole.Button, new() { Name = "Mettre à jour : Accueil 3" }).ClickAsync();
        await Assertions.Expect(dialog).ToContainTextAsync("Accueil 3");
        await RunningLinkivi.CaptureAsync(page, "maj-players-android-9");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Envoyer quand même" }).ClickAsync();
        await StateAsync(old, "confirm");
        await Assertions.Expect(Row(page, "Accueil 3")).ToHaveAttributeAsync("data-line", "ToConfirm");
        await RunningLinkivi.CaptureAsync(page, "maj-players-a-confirmer");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await RunningLinkivi.CaptureAsync(page, "maj-players-sombre");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await page.SetViewportSizeAsync(375, 812);
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "maj-players-telephone");
        await old.EvaluateAsync("window.__installed()");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Tous vos players sont à jour" })).ToBeVisibleAsync(new() { Timeout = 20_000 });

        // Nothing left to update: « Réglages » opens « Mon compte » again.
        await page.GotoAsync("/media");
        await page.Locator(".nav-button").ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "maj-players-menu-telephone");
        await settings.ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/account$"));
    }

    /// <summary>A device just paired gives its version with its first sign of life; the page counts the players when it loads.</summary>
    private static async Task CountedAsync(IPage page, ILocator settings, string count)
    {
        for (var tries = 0; tries < 10; tries++)
        {
            await page.GotoAsync("/media");
            if ((await settings.InnerTextAsync()).Contains(count, StringComparison.Ordinal))
            {
                return;
            }

            await Task.Delay(1000);
        }

        await Assertions.Expect(settings).ToContainTextAsync(count);
    }

    private static ILocator Row(IPage page, string name) => page.Locator(".player-row").Filter(new() { HasText = name });

    /// <summary>Once the device was told to update itself, its app says this.</summary>
    private static async Task StateAsync(IPage player, string state)
    {
        await player.WaitForFunctionAsync("window.LinkiviNative.updated() !== ''");
        await player.EvaluateAsync("said => window.__state(said)", state);
    }

    private async Task<IPage> ConnectedAsync(IPage page, string name, string system, string update)
    {
        var player = await linkivi.NewPageAsync("fr-CH");
        await player.AddInitScriptAsync(Shell(system, update));
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync(name);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("est connecté");
        await Assertions.Expect(digits).ToHaveCountAsync(0);
        return player;
    }
}
