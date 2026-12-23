using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// The Immich application and the company's Immich server (applications.md, rules 103 to 107 and 117; connexions.md, « Serveur Immich »):
/// installed from the Store, the server tested then connected through the fake Immich, shown in Réglages › Applications with
/// « Mise à jour automatique », then disconnected.
/// </summary>
[Trait("Category", "E2E")]
[Collection(IntegrationJourneys.Collection)]
public class ImmichTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task Immich_is_installed_from_the_Store_its_server_tested_connected_then_disconnected()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var dialog = page.GetByRole(AriaRole.Dialog);
        await page.GotoAsync("/settings/apps");
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter une application" }).ClickAsync();
        await dialog.Locator(".store-cat", new() { HasText = "Médias" }).ClickAsync();
        await dialog.Locator(".store-card .store-name", new() { HasText = "Immich" }).ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "immich-store");
        await dialog.Locator(".store-page-head").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();

        var connect = page.GetByRole(AriaRole.Dialog, new() { Name = "Connecter votre serveur Immich" });
        await connect.GetByLabel("Adresse du serveur").FillAsync("https://photos.horizon-sa.ch");
        await connect.GetByLabel("Clé d’API").FillAsync("cle-de-demonstration");
        await connect.GetByRole(AriaRole.Button, new() { Name = "Tester" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-immich-test]")).ToContainTextAsync("Connexion réussie.");
        await RunningLinkivi.CaptureAsync(page, "immich-tester");
        await page.GetByRole(AriaRole.Dialog, new() { Name = "Connecter votre serveur Immich" })
            .GetByRole(AriaRole.Button, new() { Name = "Connecter", Exact = true }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Serveur Immich connecté : photos.horizon-sa.ch.");
        await Assertions.Expect(page.Locator("[data-immich-account]")).ToContainTextAsync("photos.horizon-sa.ch");
        await Assertions.Expect(page.Locator("[data-immich-auto]")).ToHaveAttributeAsync("data-immich-auto", "on");
        await RunningLinkivi.CaptureAsync(page, "immich-serveur-connecte");

        await page.Locator("[data-immich-account] summary").ClickAsync();
        await page.Locator("[data-immich-account]").GetByRole(AriaRole.Link, new() { Name = "Déconnecter" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog, new() { Name = "Déconnecter le serveur Immich ?" }).GetByRole(AriaRole.Button, new() { Name = "Déconnecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Le serveur Immich est déconnecté.");
        await Assertions.Expect(page.Locator("[data-immich-account]")).ToContainTextAsync("Aucun compte connecté");
    }

    /// <summary>
    /// The tab « Immich » of Médias (medias.md, rule 24; maquette sections 4 and 5): the albums, an album open, the viewer of a photo, then
    /// « Copier dans la médiathèque ».
    /// </summary>
    [Fact]
    public async Task An_album_is_browsed_in_Medias_and_a_photo_copied_into_the_library()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/settings/apps?add=true&app=Immich");
        await page.GetByRole(AriaRole.Dialog).Locator(".store-page-head").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();
        var connect = page.GetByRole(AriaRole.Dialog, new() { Name = "Connecter votre serveur Immich" });
        await connect.GetByLabel("Adresse du serveur").FillAsync("https://photos.horizon-sa.ch");
        await connect.GetByLabel("Clé d’API").FillAsync("cle-de-demonstration");
        await connect.GetByRole(AriaRole.Button, new() { Name = "Connecter", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Serveur Immich connecté");

        await page.GotoAsync("/media");
        await page.Locator(".media-sources").GetByRole(AriaRole.Link, new() { Name = "Immich" }).ClickAsync();
        await Assertions.Expect(page.Locator(".picker-count")).ToHaveTextAsync("6 albums");
        await Assertions.Expect(page.Locator("[data-immich-album] img").First).ToHaveJSPropertyAsync("complete", true);
        await RunningLinkivi.CaptureAsync(page, "immich-albums");
        await page.Locator("[data-immich-album]", new() { HasText = "Vie de l'entreprise" }).Locator(".media-open").ClickAsync();
        await Assertions.Expect(page.Locator("[data-immich-path]")).ToContainTextAsync("Vie de l'entreprise");
        await Assertions.Expect(page.Locator("[data-immich-item]")).ToHaveCountAsync(24);
        await RunningLinkivi.CaptureAsync(page, "immich-album");
        await page.Locator("[data-immich-item]", new() { HasText = "IMG_1000.jpg" }).Locator(".media-open").ClickAsync();

        var viewer = page.GetByRole(AriaRole.Dialog, new() { Name = "IMG_1000.jpg" });
        await Assertions.Expect(viewer).ToContainTextAsync("1 sur 24");
        await Assertions.Expect(viewer.Locator("[data-immich-type]")).ToHaveTextAsync("Photo · 4032 × 3024 · paysage");
        await RunningLinkivi.CaptureAsync(page, "immich-visionneuse");
        // A photo taken upright, larger than the preview area, is seen whole (rule 13 bis).
        await page.GotoAsync(page.Url[..page.Url.IndexOf("&open=", StringComparison.Ordinal)]);
        await page.Locator("[data-immich-item]", new() { HasText = "IMG_1004.jpg" }).Locator(".media-open").ClickAsync();
        var picture = page.Locator("[data-viewer-stage] img");
        await Assertions.Expect(picture).ToHaveJSPropertyAsync("complete", true);
        var whole = await picture.EvaluateAsync<bool>(
            "i => { const a = i.getBoundingClientRect(), s = i.closest('[data-viewer-main]').getBoundingClientRect(); return i.naturalHeight > s.height && a.height <= s.height + 1 && a.width <= s.width + 1; }");
        Assert.True(whole, "The photo goes past its preview area.");
        await RunningLinkivi.CaptureAsync(page, "immich-visionneuse-portrait");
        await page.GoBackAsync();
        await page.Locator("[data-immich-item]", new() { HasText = "IMG_1000.jpg" }).Locator(".media-open").ClickAsync();
        await viewer.GetByRole(AriaRole.Button, new() { Name = "Copier la photo" }).ClickAsync();
        await Assertions.Expect(viewer.Locator(".canva-copy")).ToContainTextAsync("Dans la médiathèque");

        await page.GotoAsync("/media");
        await Assertions.Expect(page.Locator(".media-card", new() { HasText = "IMG_1000" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task An_album_added_to_a_list_is_copied_and_its_window_keeps_the_items_ticked()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/settings/apps?add=true&app=Immich");
        await page.GetByRole(AriaRole.Dialog).Locator(".store-page-head").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();
        var connect = page.GetByRole(AriaRole.Dialog, new() { Name = "Connecter votre serveur Immich" });
        await connect.GetByLabel("Adresse du serveur").FillAsync("https://photos.horizon-sa.ch");
        await connect.GetByLabel("Clé d’API").FillAsync("cle-de-demonstration");
        await connect.GetByRole(AriaRole.Button, new() { Name = "Connecter", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Serveur Immich connecté");

        var dialog = page.GetByRole(AriaRole.Dialog);
        await page.GotoAsync("/playlists");
        await page.GetByRole(AriaRole.Link, new() { Name = "Nouvelle liste" }).ClickAsync();
        await dialog.GetByLabel("Nom").FillAsync("Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Immich" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading, new() { Name = "Choisir un album Immich" })).ToBeVisibleAsync();
        await Assertions.Expect(dialog.Locator("[data-immich-album]")).ToHaveCountAsync(5);
        await dialog.Locator("[data-immich-album]", new() { HasText = "Équipes" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-immich-album]:has(input:checked)")).ToContainTextAsync("Équipes");
        await RunningLinkivi.CaptureAsync(page, "immich-choisir-album");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Ajouter l’album" }).ClickAsync();

        var window = page.GetByRole(AriaRole.Dialog, new() { Name = "Équipes" });
        await Assertions.Expect(window).ToBeVisibleAsync();
        for (var tries = 0; tries < 50 && await window.Locator("[data-immich-strip-item]").CountAsync() < 8; tries++)
        {
            await Task.Delay(200, TestContext.Current.CancellationToken);
            await page.ReloadAsync();
        }

        await Assertions.Expect(window.Locator("[data-immich-strip-item]")).ToHaveCountAsync(8);
        await Assertions.Expect(window.Locator("[data-immich-strip-item] img").First).ToHaveJSPropertyAsync("complete", true);
        await RunningLinkivi.CaptureAsync(page, "immich-fenetre-album");
        await window.GetByRole(AriaRole.Button, new() { Name = "Tout désélectionner" }).ClickAsync();
        await Assertions.Expect(window.Locator("[data-immich-strip-item] input:checked")).ToHaveCountAsync(0);
        await window.GetByRole(AriaRole.Button, new() { Name = "Tout sélectionner" }).ClickAsync();
        await window.Locator("[data-immich-strip-item] input[type=checkbox]").First.UncheckAsync();
        var transition = window.Locator("[data-transition-field]");
        await transition.GetByText("Glisser", new() { Exact = true }).ClickAsync();
        await transition.GetByText("Lent", new() { Exact = true }).ClickAsync();
        await transition.ScrollIntoViewIfNeededAsync();
        await SettingsColumn.ChoicesFillAsync(page);
        await RunningLinkivi.CaptureAsync(page, "immich-fenetre-transition");
        await window.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        var row = page.Locator(".content-row", new() { HasText = "Équipes" });
        await Assertions.Expect(row).ToContainTextAsync("7 éléments");
        await Assertions.Expect(row).ToContainTextAsync("Glisser · lent");
        await RunningLinkivi.CaptureAsync(page, "immich-liste");
    }
}
