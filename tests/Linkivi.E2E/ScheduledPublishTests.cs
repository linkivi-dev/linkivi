using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>Parcours P5 of ecrans.md: « Programmer la publication » from the second level of « Publier », then sent from the banner.</summary>
[Trait("Category", "E2E")]
public class ScheduledPublishTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task P5_a_publication_is_scheduled_shown_on_the_screens_and_home_pages_then_sent_from_the_banner()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Sapin.jpg", SKColors.SeaGreen));
        await ScreenTests.CreatePlaylistAsync(page, "Noël");
        var player = await linkivi.NewPageAsync("fr-CH");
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
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Noël");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.Locator(".screen-pending")).ToHaveTextAsync("À publier");

        var head = page.Locator(".page-head");
        await head.GetByLabel("Autres façons de publier").ClickAsync();
        await Assertions.Expect(head.Locator(".publish-menu")).ToBeVisibleAsync();
        await Assertions.Expect(head.Locator(".publish-menu")).ToContainTextAsync("1 écran, tout de suite");
        await RunningLinkivi.CaptureAsync(page, "ecrans-publier-menu");
        await head.GetByRole(AriaRole.Link, new() { Name = "Programmer la publication" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading)).ToHaveTextAsync("Programmer la publication");
        await Assertions.Expect(dialog.Locator(".sched-list")).ToContainTextAsync("Accueil 1");
        await Assertions.Expect(dialog.Locator(".sched-list")).ToContainTextAsync("Diffusera la liste « Noël »");
        var tomorrow = DateTime.Today.AddDays(1);
        await dialog.GetByLabel("Jour").FillAsync(tomorrow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        await dialog.GetByLabel("Heure").FillAsync("08:00");
        await RunningLinkivi.CaptureAsync(page, "ecrans-programmer");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Programmer" }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync(new Regex(@"^Publication programmée \S+ \d+ \S+ à 08:00 sur 1 écran\.$"));
        await Assertions.Expect(page.Locator(".screen-pending.is-scheduled")).ToContainTextAsync("08:00");
        var banner = page.Locator(".schedule-bar");
        await Assertions.Expect(banner).ToContainTextAsync("Publication programmée");
        await Assertions.Expect(head.GetByRole(AriaRole.Button, new() { Name = "Publier", Exact = true })).ToHaveCountAsync(0);
        await Assertions.Expect(player.Locator(".layer.visible")).ToHaveCountAsync(0);
        await RunningLinkivi.CaptureAsync(page, "ecrans-programmee");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await page.EvaluateAsync("Promise.all(document.getAnimations().map(a => a.finished))");
        await RunningLinkivi.CaptureAsync(page, "ecrans-programmee-sombre");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });

        await page.GotoAsync("/");
        await Assertions.Expect(page.Locator(".todo.is-info").First).ToContainTextAsync("sera publié");
        await Assertions.Expect(page.Locator("[data-stat=pending]")).ToHaveTextAsync("1");
        await Assertions.Expect(page.Locator(".act-list")).ToContainTextAsync("a programmé la publication de l'écran « Accueil 1 »");
        await RunningLinkivi.CaptureAsync(page, "accueil-programmee");

        await page.GotoAsync("/screens");
        await banner.GetByRole(AriaRole.Button, new() { Name = "Publier maintenant" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("Publié sur 1 écran.");
        await Assertions.Expect(banner).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator(".screen-pending")).ToHaveCountAsync(0);
        await Assertions.Expect(player.Locator(".layer.visible")).ToHaveJSPropertyAsync("naturalWidth", 1920);

        await page.SetViewportSizeAsync(375, 760);
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await dialog.GetByLabel("Nom").FillAsync("Accueil 2");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await page.GotoAsync("/screens?schedule=new");
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "ecrans-programmer-telephone");
    }
}
