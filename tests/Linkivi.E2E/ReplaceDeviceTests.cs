using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>« Remplacer l'appareil » (ecrans.md, rules 10 bis to 10 quater): a second player takes the place of the first one.</summary>
[Trait("Category", "E2E")]
public class ReplaceDeviceTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task A_new_player_takes_the_place_of_a_broken_one_and_the_old_one_goes_back_to_a_code()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Façade.jpg", SKColors.SteelBlue));
        await ScreenTests.CreatePlaylistAsync(page, "Bienvenue");
        var old = await linkivi.NewPageAsync("fr-CH");
        await old.SetViewportSizeAsync(1280, 720);
        await old.GotoAsync("/player");
        var oldDigits = old.Locator(".code-screen .digits");
        await Assertions.Expect(oldDigits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await oldDigits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Hall 1");
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Bienvenue");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await Assertions.Expect(old.Locator(".layer.visible")).ToHaveJSPropertyAsync("naturalWidth", 1920);

        var fresh = await linkivi.NewPageAsync("fr-CH");
        await fresh.SetViewportSizeAsync(1280, 720);
        await fresh.GotoAsync("/player");
        var freshDigits = fresh.Locator(".code-screen .digits");
        await Assertions.Expect(freshDigits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));

        await page.GetByRole(AriaRole.Link, new() { Name = "Hall 1", Exact = true }).ClickAsync();
        await dialog.Locator(".device-info summary").ClickAsync();
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Remplacer l'appareil…" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("#replace-title")).ToHaveTextAsync("Remplacer l'appareil de « Hall 1 »");
        var replace = dialog.GetByRole(AriaRole.Button, new() { Name = "Remplacer" });
        await Assertions.Expect(replace).ToBeDisabledAsync();
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await freshDigits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator("[data-code-result]")).ToContainTextAsync(new Regex(@"Appareil trouvé\s*Navigateur · 1280 × 720"));
        await Assertions.Expect(dialog.Locator("[data-format-warning]")).ToBeHiddenAsync();
        await Assertions.Expect(replace).ToBeEnabledAsync();
        await Assertions.Expect(dialog.Locator("[data-stage-content] img.fit").First).ToHaveJSPropertyAsync("naturalWidth", 1920);
        await RunningLinkivi.CaptureAsync(page, "ecrans-remplacer");
        await replace.ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("« Hall 1 » utilise maintenant le nouvel appareil.");
        await Assertions.Expect(fresh.Locator(".layer.visible")).ToHaveJSPropertyAsync("naturalWidth", 1920);
        await Assertions.Expect(old.Locator(".code-screen")).ToBeVisibleAsync(new() { Timeout = 30_000 });
        await RunningLinkivi.CaptureAsync(page, "ecrans-remplace");
    }
}
