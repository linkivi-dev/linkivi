using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>Players.md, rule 5 bis: the QR code of the code screen opens « Connecter un écran » on a phone with the code typed.</summary>
[Trait("Category", "E2E")]
public class QrCodeTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task Scanning_the_QR_code_with_a_phone_opens_Connecter_un_ecran_with_the_code_typed()
    {
        var email = AccountJourneys.NewEmail();
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, await linkivi.NewPageAsync("fr-CH"), email);
        var phone = await linkivi.NewPageAsync("fr-CH");
        await phone.SetViewportSizeAsync(390, 844);

        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        var qr = player.Locator(".code-qr");
        await Assertions.Expect(qr).ToBeVisibleAsync();
        await Assertions.Expect(qr).ToContainTextAsync("Ou scannez avec votre téléphone");
        var code = (await digits.InnerTextAsync()).Replace(" ", "", StringComparison.Ordinal);
        var link = await qr.Locator(".qr-picture").GetAttributeAsync("data-link");
        Assert.Equal($"{linkivi.BaseAddress.ToString().TrimEnd('/')}/screens?connect=true&code={code}", link);
        await Assertions.Expect(player.Locator(".boot-screen")).ToHaveCountAsync(0, new() { Timeout = 15_000 });
        await RunningLinkivi.CaptureAsync(player, "player-code-qr");

        await phone.GotoAsync(link!);
        await phone.Locator("#email").FillAsync(email);
        await phone.Locator("#password").FillAsync(AccountJourneys.Password);
        await phone.GetByRole(AriaRole.Button, new() { Name = "Se connecter", Exact = true }).ClickAsync();

        var dialog = phone.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(dialog.GetByLabel("Code", new() { Exact = true })).ToHaveValueAsync(code);
        await Assertions.Expect(dialog.Locator("[data-code-title]")).ToContainTextAsync("Écran trouvé");
        await RunningLinkivi.CaptureAsync(phone, "telephone-connecter-qr");
        await dialog.GetByLabel("Nom").FillAsync("Hall");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(phone.GetByRole(AriaRole.Status)).ToHaveTextAsync("« Hall » est connecté.");
        await Assertions.Expect(qr).ToBeHiddenAsync(new() { Timeout = 15_000 });
    }

    [Fact]
    public async Task A_code_that_is_not_six_digits_is_not_typed()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/screens?connect=true&code=12ab56");
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog).GetByLabel("Code", new() { Exact = true })).ToHaveValueAsync("");
    }
}
