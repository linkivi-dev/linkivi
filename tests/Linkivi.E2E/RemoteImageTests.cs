using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// « Voir l'aperçu » gives the image upright, however the screen is hung (players.md, rules 16, 16 bis and 47). The device is the web player whose
/// fake app gives a real capture of the window, turned as the screen receives it.
/// </summary>
[Trait("Category", "E2E")]
public class RemoteImageTests(RunningLinkivi linkivi)
{
    private const string FakeShell = """
        window.LinkiviNative = {
          shell: () => JSON.stringify({ type: "androidtv", version: "9.9" }),
          keep: () => undefined, file: () => "", share: () => 0, report: () => undefined, forget: () => undefined,
          capture: () => { window.__image = ""; window.__shoot().then((image) => { window.__image = image; }); },
          captured: () => window.__image,
        };
        """;

    /// <summary>What the stage is told by the state of the screen, and the size of the image that must come.</summary>
    private static readonly (string Classes, int Width, int Height)[] Hung =
    [
        ("", 960, 540), ("mirror-x", 960, 540), ("mirror-x mirror-y", 960, 540),
        ("turn-90", 540, 960), ("turn-270", 540, 960), ("turn-90 mirror-y", 540, 960), ("turn-270 mirror-x", 540, 960),
    ];

    [Fact]
    public async Task The_image_of_the_screen_comes_upright_however_the_screen_is_hung()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        var email = AccountJourneys.NewEmail();
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, email);
        await linkivi.GiveOfferAsync(email, "Pro");
        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.ExposeFunctionAsync("__shoot", async () =>
            Convert.ToBase64String(await player.ScreenshotAsync(new() { Type = ScreenshotType.Jpeg, Quality = 90 })));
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
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await dialog.GetByText("À distance", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(player.Locator(".stage")).ToBeAttachedAsync();

        foreach (var (classes, width, height) in Hung)
        {
            // Four corners of the picture as people see it: red, green, blue, white from the top left, line by line.
            await player.EvaluateAsync("""
                (classes) => {
                  const stage = document.querySelector(".stage");
                  stage.className = "stage " + classes;
                  document.querySelector("#corners")?.remove();
                  const corners = document.createElement("div");
                  corners.id = "corners";
                  corners.style.cssText = "position:absolute;inset:0;z-index:99;display:grid;grid-template:1fr 1fr/1fr 1fr";
                  corners.innerHTML = ["#f00", "#0f0", "#00f", "#fff"].map((c) => `<i style="background:${c}"></i>`).join("");
                  stage.append(corners);
                }
                """, classes);
            var image = dialog.Locator("[data-shot-image]");
            var before = await image.GetAttributeAsync("src");
            await dialog.Locator("[data-shot-ask]:visible").ClickAsync();
            await Assertions.Expect(image).Not.ToHaveAttributeAsync("src", before ?? "", new() { Timeout = 15_000 });
            await Assertions.Expect(image).ToHaveJSPropertyAsync("naturalWidth", width);
            await Assertions.Expect(image).ToHaveJSPropertyAsync("naturalHeight", height);
            var corners = await image.EvaluateAsync<string>("""
                (image) => {
                  const canvas = document.createElement("canvas");
                  [canvas.width, canvas.height] = [image.naturalWidth, image.naturalHeight];
                  const context = canvas.getContext("2d");
                  context.drawImage(image, 0, 0);
                  return [[0.25, 0.25], [0.75, 0.25], [0.25, 0.75], [0.75, 0.75]].map(([x, y]) => {
                    const [r, g, b] = context.getImageData(canvas.width * x, canvas.height * y, 1, 1).data;
                    return [r, g, b].map((v) => (v > 128 ? 1 : 0)).join("");
                  }).join(" ");
                }
                """);
            Assert.Equal($"{classes}: 100 010 001 111", $"{classes}: {corners}");
        }
    }
}
