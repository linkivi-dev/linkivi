using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>
/// Parcours P8 of ecrans.md: a screen driven from a distance, by its window then by its « … » menu. The device is the web player with a fake of
/// the Android app's bridge (players.md, rules 43 to 47).
/// </summary>
[Trait("Category", "E2E")]
public class RemoteTests(RunningLinkivi linkivi)
{
    private const string FakeShell = """
        (() => {
          const local = {};
          let refetched = 1;
          const take = async (token, url) => {
            const response = await fetch(url, { headers: { Authorization: "Bearer " + token } });
            local[url] = URL.createObjectURL(await response.blob());
          };
          window.LinkiviNative = {
            shell: () => JSON.stringify({ type: "androidtv", version: "9.9" }),
            keep: (token, urls) => JSON.parse(urls).filter((url) => !(url in local)).forEach((url) => take(token, url)),
            file: (url) => local[url] || "",
            share: () => 0,
            report: () => undefined,
            forget: () => undefined,
            restart: () => { sessionStorage.setItem("restarts", 1 + Number(sessionStorage.getItem("restarts") ?? 0)); location.reload(); },
            refetch: () => { refetched = 0.4; window.setTimeout(() => { refetched = 1; }, 5000); },
            refetched: () => refetched,
            capture(side) {
              const canvas = document.createElement("canvas");
              [canvas.width, canvas.height] = [side, side * 9 / 16];
              const picture = document.querySelector(".layer.visible");
              canvas.getContext("2d").drawImage(picture, 0, 0, canvas.width, canvas.height);
              window.__image = canvas.toDataURL("image/jpeg").split(",")[1];
            },
            captured: () => window.__image,
          };
        })();
        """;

    [Fact]
    public async Task P8_a_screen_sleeps_wakes_restarts_publishes_and_gives_its_image_from_a_distance()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        var email = AccountJourneys.NewEmail();
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, email);
        await PlaylistTests.ImportAsync(page, ("Siège.jpg", SKColors.SeaGreen), ("Façade.jpg", SKColors.SteelBlue));
        await ListSchedulingTests.CreatePlaylistAsync(page, "Bienvenue", 0);
        var player = await ConnectedAsync(page);
        var dialog = page.GetByRole(AriaRole.Dialog);
        var status = page.GetByRole(AriaRole.Status);

        // Essentiel: the tab says that Pro has it, the cards have no menu.
        await page.GotoAsync("/screens");
        await Assertions.Expect(page.Locator(".screen-card")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".screen-more, .zone-more")).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await dialog.GetByText("À distance", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Link, new() { Name = "Passer à Pro" })).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "distance-essentiel");
        await linkivi.GiveOfferAsync(email, "Pro");

        // One image per click.
        await page.GotoAsync("/screens");
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await dialog.GetByText("À distance", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-shot-image]")).ToBeHiddenAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Voir l’aperçu" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-shot-image]")).ToHaveJSPropertyAsync("naturalWidth", 960);
        await Assertions.Expect(dialog.Locator("[data-shot-time]")).ToHaveTextAsync(new Regex(@"^Image prise à \d\d:\d\d:\d\d$"));
        await Assertions.Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "Nouvel aperçu" })).ToBeEnabledAsync();
        await RunningLinkivi.CaptureAsync(page, "distance-onglet");

        // Asleep until someone wakes it.
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Mettre en veille" }).ClickAsync();
        await Assertions.Expect(dialog.GetByLabel("Jusqu’à ce que je le réveille")).ToBeCheckedAsync();
        await RunningLinkivi.CaptureAsync(page, "distance-veille-choix");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Mettre en veille" }).ClickAsync();
        await Assertions.Expect(status).ToHaveTextAsync("« Accueil 1 » se met en veille.");
        await Assertions.Expect(player.Locator(".stage.asleep")).ToBeAttachedAsync();
        await Assertions.Expect(dialog.Locator("[data-command=Received]")).ToContainTextAsync("Mise en veille · Claire");
        await RunningLinkivi.CaptureAsync(page, "distance-en-veille");
        await page.GotoAsync("/screens");
        await Assertions.Expect(page.Locator(".screen-card")).ToContainTextAsync(new Regex(@"En veille depuis \d\d:\d\d, par Claire"));

        // Woken by the menu of its card.
        var more = page.GetByLabel("Autres actions pour Accueil 1").First;
        await more.ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "distance-menu-carte");
        await page.GetByRole(AriaRole.Button, new() { Name = "Réveiller" }).First.ClickAsync();
        await Assertions.Expect(status).ToHaveTextAsync("« Accueil 1 » se réveille.");
        await ListSchedulingTests.WaitForColorAsync(player, "green");

        // Forced although up to date, followed until every file is taken again.
        await page.GotoAsync("/screens?open=" + await page.Locator("[data-screen]").First.GetAttributeAsync("data-screen") + "&tab=remote");
        await Assertions.Expect(dialog.Locator("[data-remote-publication]")).ToContainTextAsync("À jour, publié à");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Forcer publier" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-remote-publication]")).ToHaveTextAsync("Envoi à l’écran… 40 %");
        await RunningLinkivi.CaptureAsync(page, "distance-envoi");
        await Assertions.Expect(dialog.Locator("[data-remote-publication]")).ToContainTextAsync("À jour", new() { Timeout = 15_000 });

        // The player starts again.
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Redémarrer", Exact = true }).ClickAsync();
        await Assertions.Expect(status).ToHaveTextAsync("Le player de « Accueil 1 » redémarre.");
        await player.WaitForFunctionAsync("sessionStorage.getItem('restarts') === '1'");
        await ListSchedulingTests.WaitForColorAsync(player, "green");

        // A change waits: it is named before it leaves with the forced publication, asked on the whole zone.
        await dialog.GetByText("Réglages", new() { Exact = true }).ClickAsync();
        await dialog.GetByLabel("Nom").FillAsync("Entrée");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await page.GotoAsync("/screens");
        await page.Locator(".zone-more > summary").ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "distance-menu-zone");
        await page.Locator(".zone-more").GetByRole(AriaRole.Button, new() { Name = "Forcer publier" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-force]")).ToContainTextAsync("Nouveau nom : Entrée");
        await RunningLinkivi.CaptureAsync(page, "distance-forcer");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Forcer publier" }).ClickAsync();
        await Assertions.Expect(status).ToHaveTextAsync("1 écran publié : il reprend tous ses fichiers.");

        // « Voir l'aperçu » of the card opens the window and asks for one image.
        await page.GetByLabel("Autres actions pour Entrée").First.ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Voir l’aperçu" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-shot-image]")).ToBeVisibleAsync(new() { Timeout = 20_000 });
        Assert.DoesNotContain("see=", page.Url, StringComparison.Ordinal);

        // With a programmed standby, « Mettre en veille » proposes first to wake with it.
        await page.GotoAsync("/schedules?new=true&kind=sleep&preset=nights");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Programmer", Exact = true }).ClickAsync();
        await page.GotoAsync("/screens");
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");
        await page.GotoAsync("/screens?sleep=" + await page.Locator("[data-screen]").First.GetAttributeAsync("data-screen"));
        await Assertions.Expect(dialog.GetByLabel(new Regex(@"^Jusqu’au prochain réveil programmé \((demain )?06:00\)$"))).ToBeCheckedAsync();
        await RunningLinkivi.CaptureAsync(page, "distance-veille-programmee");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Mettre en veille" }).ClickAsync();
        await Assertions.Expect(page.Locator(".screen-card")).ToContainTextAsync(new Regex("En veille jusqu’à (demain )?06:00, par Claire"));
        await RunningLinkivi.CaptureAsync(page, "distance-en-veille-programmee");

        await page.SetViewportSizeAsync(375, 812);
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "distance-telephone");
    }

    private async Task<IPage> ConnectedAsync(IPage page)
    {
        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.AddInitScriptAsync(FakeShell);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("est connecté");
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Bienvenue");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");
        await ListSchedulingTests.WaitForColorAsync(player, "green");
        return player;
    }
}
