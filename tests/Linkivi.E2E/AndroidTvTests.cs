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
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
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

    /// <summary>
    /// A device whose browser cannot read a kept video (players.md, rules 12 and 26): the player skips it and tells the hidden settings why.
    /// </summary>
    [Fact]
    public async Task A_video_the_device_cannot_read_is_skipped_and_its_error_reported()
    {
        var page = await VideoListAsync();

        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(720, 1280);
        await player.AddInitScriptAsync("""
            window.__reports = [];
            window.LinkiviNative = {
              shell: () => JSON.stringify({ type: "androidtv", version: "9.9" }),
              keep: () => undefined, forget: () => undefined, share: () => 0,
              file: () => "/player/kept/video",
              report: (json) => window.__reports.push(JSON.parse(json)),
            };
            """);
        await player.RouteAsync("**/player/kept/video", route =>
            route.FulfillAsync(new() { Status = 200, ContentType = "video/mp4", BodyBytes = new byte[1000] }));
        await player.GotoAsync("/player");
        await ConnectAsync(page, player);

        await Assertions.Expect(player.Locator(".neutral-screen.visible")).ToContainTextAsync("Borne", new() { Timeout = 15000 });
        var error = await player.EvaluateAsync<string>("window.__reports[window.__reports.length - 1].videoError");
        Assert.Matches("^load · code 4 .* · H.264 (no|maybe|probably)$", error);
    }

    /// <summary>A browser without H.264 in an app that plays videos itself (players.md, rule 23 bis): the app is told what to play and where, under a page left open there.</summary>
    [Fact]
    public async Task A_video_the_browser_cannot_read_is_played_by_the_app_under_the_page()
    {
        var page = await VideoListAsync();

        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(720, 1280);
        await player.AddInitScriptAsync("""
            HTMLMediaElement.prototype.canPlayType = () => "";
            window.__calls = [];
            window.__places = {};
            const videos = {};
            const call = (name, id, ...rest) => window.__calls.push([name, id, ...rest].join(" "));
            window.LinkiviNative = {
              shell: () => JSON.stringify({ type: "androidtv", version: "9.9" }),
              keep: () => undefined, forget: () => undefined, share: () => 0, report: () => undefined,
              file: () => "/player/kept/video",
              videoOpen: (id, source) => { call("open", id, source); videos[id] = { at: 0, since: 0, opened: Date.now() }; },
              videoPlay: (id) => { call("play", id); videos[id].since = Date.now(); },
              videoPause: (id) => call("pause", id),
              videoSeek: (id, seconds) => { videos[id].at = seconds; },
              videoVolume: (id, volume) => call("volume", id, volume),
              videoPlace: (id, json) => { window.__places[id] = JSON.parse(json); },
              videoClose: (id) => { delete videos[id]; },
              videoFrame: () => "",
              videoState: (id) => {
                const video = videos[id];
                const ready = Date.now() - video.opened > 150;
                const time = video.at + (video.since ? (Date.now() - video.since) / 1000 : 0);
                return JSON.stringify({ status: ready ? "ready" : "loading", playing: video.since > 0 && time < 30, ended: time >= 30,
                  time: Math.min(30, time), duration: ready ? 30 : 0, width: ready ? 1920 : 0, height: ready ? 1080 : 0, error: "" });
              },
            };
            """);
        await player.GotoAsync("/player");
        await ConnectAsync(page, player);

        await player.WaitForFunctionAsync("window.__calls.some((call) => call.startsWith('play'))", null, new() { Timeout = 15000 });
        // The 16/9 picture whole and centred in the upright screen, fully faded in.
        await player.WaitForFunctionAsync("""
            Object.values(window.__places).some((at) => at.alpha === 1 && at.x === 360 && at.y === 640 && at.angle === 0
              && Math.round(at.picture.width) === 720 && Math.round(at.picture.top) === 438 && Math.round(at.picture.height) === 405)
            """);
        Assert.Contains("open", await player.EvaluateAsync<string>("window.__calls.find((call) => call.endsWith('/player/kept/video'))"));
        Assert.Equal("rgba(0, 0, 0, 0)", await player.EvaluateAsync<string>("getComputedStyle(document.body).backgroundColor"));
        await Assertions.Expect(player.Locator(".neutral-screen.visible")).ToHaveCountAsync(0);
    }

    private async Task<IPage> VideoListAsync()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/media?import=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Choisir des fichiers").SetInputFilesAsync(new FilePayload { Name = "Visite.webm", MimeType = "video/webm", Buffer = await VideoTests.WebmAsync() });
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Importer" }).ClickAsync();
        await Assertions.Expect(page.Locator(".media-card", new() { HasText = "Visite" })).ToContainTextAsync("1920 × 1080", new() { Timeout = 15000 });
        await page.GotoAsync("/playlists?new=true");
        await dialog.GetByLabel("Nom").FillAsync("Visites");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Vidéo" }).ClickAsync();
        await dialog.Locator(".tile", new() { HasText = "Visite" }).ClickAsync();
        await page.Locator("[data-picker-add]").ClickAsync();
        await Assertions.Expect(page.Locator(".content-row")).ToHaveCountAsync(1);
        return page;
    }

    private static async Task ConnectAsync(IPage page, IPage player)
    {
        var dialog = page.GetByRole(AriaRole.Dialog);
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Borne");
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Visites");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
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
        await page.GetByRole(AriaRole.Link, new() { Name = "Players", Exact = true }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/settings/players$"));
        await Assertions.Expect(page.GetByRole(AriaRole.Region, new() { Name = "Android" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText(new Regex(@"version 1\.0\.1042 · 2[,.]0 Mo"))).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".android-url")).ToHaveTextAsync(new Regex("/android$"));

        var download = await page.RunAndWaitForDownloadAsync(() => page.GetByRole(AriaRole.Link, new() { Name = "Télécharger", Exact = true }).ClickAsync());
        Assert.Equal("Linkivi-1.0.1042.apk", download.SuggestedFilename);
        await RunningLinkivi.CaptureAsync(page, "reglages-players");
    }
}
