using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// The object store of the media in Console › Intégrations (administration.md, rules 24 to 27; maquette console-stockage-medias.html) with
/// the fake store: a public bucket is refused, the right one is tested then saved, and the block shows the object store in use.
/// </summary>
[Trait("Category", "E2E")]
[Collection(IntegrationJourneys.Collection)]
public class StorageConsoleTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task The_team_plugs_an_object_store_and_new_media_go_there()
    {
        var team = await IntegrationJourneys.TeamAsync(linkivi);
        await team.GotoAsync("/console/integrations");
        var storage = team.Locator("[data-block='Storage']");
        await Assertions.Expect(storage.Locator("[data-storage='disk']")).ToContainTextAsync("Utilisé");
        await storage.Locator("[data-storage='store'] .row-actions a").ClickAsync();

        var dialog = team.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" })).ToBeDisabledAsync();
        await dialog.GetByLabel("Nom du conteneur (bucket)").FillAsync("public-medias");
        await dialog.GetByLabel("Clé d'accès").FillAsync("EK7Q0B3XWZ9LP2M9");
        await dialog.GetByLabel("Clé secrète").FillAsync("s3-secret-e2e");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Tester" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-storage-result='BucketPublic']")).ToContainTextAsync("rendez-le privé");
        await AccountJourneys.CloseRefusalAsync(team);
        await dialog.GetByLabel("Nom du conteneur (bucket)").FillAsync("linkivi-medias");
        await dialog.GetByLabel("Clé secrète").FillAsync("s3-secret-e2e");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Tester à nouveau" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-storage-result='Accepted']")).ToContainTextAsync("Le stockage répond.");
        await Assertions.Expect(dialog.Locator("[data-storage-checks]")).ToContainTextAsync("Écrit, lu, effacé");
        await RunningLinkivi.CaptureAsync(team, "integrations-stockage-teste");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToContainTextAsync("Le stockage objet est branché.");
        await Assertions.Expect(storage.Locator("[data-storage-state]")).ToHaveTextAsync("Utilisé");
        await RunningLinkivi.CaptureAsync(team, "integrations-stockage-bloc");
        await team.GotoAsync("/console/integrations?plug=storage");
        var plugged = team.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(plugged.Locator("[data-storage-bucket]")).ToHaveTextAsync("linkivi-medias");
        await Assertions.Expect(plugged.Locator("[data-journal]")).ToContainTextAsync("Accès des navigateurs réglé");
        await RunningLinkivi.CaptureAsync(team, "integrations-stockage-branche");
    }
}
