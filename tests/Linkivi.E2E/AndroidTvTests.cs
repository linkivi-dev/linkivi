using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>
/// The Android TV shell seen from Linkivi (players.md, rules 20, 23 and 25; organisations.md, rule 4 bis; ADR 0023): the player
/// with the app's bridge keeps its files through the app and reports the settings code; managers see and change that code.
/// </summary>
[Trait("Category", "E2E")]
public class AndroidTvTests(RunningLinkivi linkivi)
{
    /// <summary>A fake of the app's bridge: it downloads what the player asks to keep, with the token, as the app does.</summary>
    private const string FakeShell = """
        (() => {
          const local = {}, shares = {};
          window.__shell = { kept: [], reports: [] };
          async function download(token, url) {
            shares[url] = 0.5;
            const response = await fetch(url, { headers: { Authorization: "Bearer " + token } });
            local[url] = URL.createObjectURL(await response.blob());
          }
          window.LinkiviNative = {
            shell: () => JSON.stringify({ type: "androidtv", version: "9.9" }),
            keep(token, urls) {
              window.__shell.kept = JSON.parse(urls);
              window.__shell.kept.forEach((url) => { if (!(url in shares)) download(token, url); });
            },
            file: (url) => local[url] || "",
            share: (url) => shares[url] ?? 0,
            report: (json) => window.__shell.reports.push(JSON.parse(json)),
            forget: () => undefined,
          };
        })();
        """;

    [Fact]
    public async Task The_player_in_the_app_keeps_its_files_through_the_app_and_gets_the_settings_code()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Siège.jpg", SKColors.SeaGreen));
        await ScreenTests.CreatePlaylistAsync(page, "Siège");
        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.AddInitScriptAsync(FakeShell);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));

        await page.GotoAsync("/screens?connect=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog).ToContainTextAsync("Android TV · 1280 × 720");
        await dialog.GetByLabel("Nom").FillAsync("Hall");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("« Hall » est connecté.");
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Hall", Exact = true }).ClickAsync();
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Siège");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");

        var image = player.Locator(".layer.visible");
        await Assertions.Expect(image).ToHaveJSPropertyAsync("naturalWidth", 1920);
        var kept = await player.EvaluateAsync<string[]>("window.__shell.kept");
        var report = await player.EvaluateAsync<JsonElement>("window.__shell.reports[window.__shell.reports.length - 1]");
        Assert.Single(kept);
        Assert.StartsWith("/api/player/v1/media/", kept[0], StringComparison.Ordinal);
        Assert.Equal("Hall", report.GetProperty("name").GetString());
        Assert.True(report.GetProperty("online").GetBoolean());
        Assert.Matches("^[0-9]{4}$", report.GetProperty("settingsCode").GetString());

        await page.GotoAsync("/organization/settings");
        await Assertions.Expect(page.Locator(".screen-code")).ToHaveTextAsync(report.GetProperty("settingsCode").GetString()!);
        await page.GotoAsync("/screens");
        await Assertions.Expect(page.GetByText("Android TV · player 9.9")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_manager_sees_and_changes_the_settings_code_of_the_screens()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/organization/settings");
        var code = page.Locator(".screen-code");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Code des réglages des écrans" })).ToBeVisibleAsync();
        await Assertions.Expect(code).ToHaveTextAsync(new Regex(@"^\d{4}$"));
        var first = await code.InnerTextAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Changer le code" }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("Nouveau code enregistré. Les écrans le reçoivent dans la minute.");
        await Assertions.Expect(code).ToHaveTextAsync(new Regex(@"^\d{4}$"));
        Assert.NotEqual(first, await code.InnerTextAsync());
        await Assertions.Expect(page.GetByLabel("Nom de l'entreprise")).Not.ToHaveValueAsync("");
        await RunningLinkivi.CaptureAsync(page, "reglages-code-ecrans");
    }

    [Fact]
    public async Task The_android_app_is_downloaded_from_the_sign_in_page_and_from_the_settings()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.GotoAsync("/login");
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Télécharger l'app Android" })).ToHaveAttributeAsync("href", "/android");

        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/settings/widgets");
        await page.GetByRole(AriaRole.Link, new() { Name = "Players" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/settings/players$"));
        await Assertions.Expect(page.GetByRole(AriaRole.Region, new() { Name = "Android" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText(new Regex(@"version 1\.0\.42 · 2[,.]0 Mo"))).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".android-url")).ToHaveTextAsync(new Regex("/android$"));

        var download = await page.RunAndWaitForDownloadAsync(() => page.GetByRole(AriaRole.Link, new() { Name = "Télécharger", Exact = true }).ClickAsync());
        Assert.Equal("Linkivi-1.0.42.apk", download.SuggestedFilename);
        await RunningLinkivi.CaptureAsync(page, "reglages-players");
    }
}
