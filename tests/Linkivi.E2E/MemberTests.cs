using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

[Trait("Category", "E2E")]
public class MemberTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task P1_to_P3_an_owner_invites_an_editor_limited_to_one_zone_changes_then_deactivates_and_removes_them()
    {
        var owner = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, owner, AccountJourneys.NewEmail());
        await owner.GotoAsync("/organization/zones?new=true");
        await owner.GetByRole(AriaRole.Dialog).GetByLabel("Nom").FillAsync("Accueil");
        await owner.GetByRole(AriaRole.Button, new() { Name = "Créer" }).ClickAsync();

        await owner.GetByRole(AriaRole.Navigation, new() { Name = "Menu principal" }).GetByRole(AriaRole.Link, new() { Name = "Organisation" }).ClickAsync();
        await Assertions.Expect(owner).ToHaveURLAsync(new Regex("/organization/members$"));
        await Assertions.Expect(owner.GetByText("Personne d'autre pour l'instant")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(owner, "membres-seule");

        var email = $"lucas.{Guid.NewGuid():N}@horizon-sa.test";
        await owner.GetByRole(AriaRole.Link, new() { Name = "Inviter un membre" }).ClickAsync();
        var dialog = owner.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Adresse e-mail").FillAsync(email);
        await dialog.GetByLabel("Éditeur").CheckAsync();
        await dialog.GetByLabel("Certaines zones").CheckAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Envoyer l'invitation" }).ClickAsync();
        await Assertions.Expect(dialog.GetByText("Cochez au moins une zone.")).ToBeVisibleAsync();
        await dialog.GetByLabel("Accueil").CheckAsync();
        await RunningLinkivi.CaptureAsync(owner, "membres-inviter");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Envoyer l'invitation" }).ClickAsync();
        await Assertions.Expect(owner.GetByRole(AriaRole.Status)).ToHaveTextAsync("Invitation envoyée.");
        await Assertions.Expect(owner.GetByRole(AriaRole.List, new() { Name = "Invitations en attente" })).ToContainTextAsync(email);

        var invited = await linkivi.NewPageAsync("fr-CH");
        await invited.GotoAsync(linkivi.LastLinkTo(email));
        await Assertions.Expect(invited.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Rejoindre Horizon SA");
        await Assertions.Expect(invited.GetByText("Claire Martin vous invite comme éditeur pour : Accueil.")).ToBeVisibleAsync();
        await invited.GetByLabel("Votre nom").FillAsync("Lucas Bernard");
        await invited.GetByLabel("Mot de passe").FillAsync(AccountJourneys.Password);
        await RunningLinkivi.CaptureAsync(invited, "invitation-creer-compte");
        await invited.GetByRole(AriaRole.Button, new() { Name = "Créer mon compte et rejoindre" }).ClickAsync();
        await Assertions.Expect(invited).ToHaveURLAsync(new Regex("/$"));
        await invited.GotoAsync("/organization");
        await Assertions.Expect(invited.GetByText("Dans Horizon SA, vous êtes Éditeur. Vous voyez les zones Accueil.")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(invited, "membres-page-reservee");

        await owner.GotoAsync("/organization/members");
        var lucas = owner.Locator(".member-row", new() { HasText = "Lucas Bernard" });
        await Assertions.Expect(lucas).ToContainTextAsync("Éditeur");
        await Assertions.Expect(lucas.Locator(".member-scope")).ToHaveTextAsync("Accueil");
        await RunningLinkivi.CaptureAsync(owner, "membres");

        await lucas.GetByRole(AriaRole.Link, new() { Name = "Modifier Lucas Bernard" }).ClickAsync();
        await dialog.GetByLabel("Lecteur").CheckAsync();
        await dialog.GetByLabel("Toute l'organisation").CheckAsync();
        await RunningLinkivi.CaptureAsync(owner, "membres-modifier");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(owner.GetByRole(AriaRole.Status)).ToHaveTextAsync("Membre modifié.");
        await Assertions.Expect(lucas.Locator(".member-role")).ToHaveTextAsync("Lecteur");
        await Assertions.Expect(lucas.Locator(".member-scope")).ToHaveTextAsync("Toute l'organisation");
        await invited.GotoAsync("/organization");
        await Assertions.Expect(invited.GetByText("Dans Horizon SA, vous êtes Lecteur. Vous voyez toute l'organisation.")).ToBeVisibleAsync();

        await lucas.GetByLabel("Autres actions pour Lucas Bernard").ClickAsync();
        await lucas.GetByRole(AriaRole.Link, new() { Name = "Désactiver" }).ClickAsync();
        await RunningLinkivi.CaptureAsync(owner, "membres-desactiver");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Désactiver" }).ClickAsync();
        await Assertions.Expect(owner.GetByRole(AriaRole.Status)).ToHaveTextAsync("Membre désactivé.");
        await Assertions.Expect(lucas.Locator(".member-state")).ToHaveTextAsync("Désactivé");

        await invited.GotoAsync("/");
        await Assertions.Expect(invited.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Votre accès à cette organisation est suspendu");
        await RunningLinkivi.CaptureAsync(invited, "membres-acces-suspendu");

        await lucas.GetByRole(AriaRole.Link, new() { Name = "Réactiver Lucas Bernard" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Réactiver" }).ClickAsync();
        await Assertions.Expect(owner.GetByRole(AriaRole.Status)).ToHaveTextAsync("Membre réactivé.");
        await invited.GotoAsync("/organization");
        await Assertions.Expect(invited.GetByText("Dans Horizon SA, vous êtes Lecteur. Vous voyez toute l'organisation.")).ToBeVisibleAsync();

        await lucas.GetByLabel("Autres actions pour Lucas Bernard").ClickAsync();
        await lucas.GetByRole(AriaRole.Link, new() { Name = "Retirer de l'organisation" }).ClickAsync();
        await RunningLinkivi.CaptureAsync(owner, "membres-retirer");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Retirer" }).ClickAsync();
        await Assertions.Expect(owner.GetByRole(AriaRole.Status)).ToHaveTextAsync("Membre retiré de l'organisation.");
        await Assertions.Expect(lucas).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task On_a_phone_the_members_list_stacks_each_person()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(375, 760);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/organization/members?invite=true");
        await page.GetByRole(AriaRole.Dialog).GetByLabel("Adresse e-mail").FillAsync($"ines.{Guid.NewGuid():N}@horizon-sa.test");
        await page.GetByRole(AriaRole.Button, new() { Name = "Envoyer l'invitation" }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("Invitation envoyée.");
        var wide = await page.EvaluateAsync<string>("document.documentElement.scrollWidth + ' ' + document.fonts.status + ' ' + Array.from(document.querySelectorAll('*')).filter(e => e.getBoundingClientRect().right > 376 || e.scrollWidth > e.clientWidth + 1).map(e => e.tagName + '.' + e.className + ':' + Math.round(e.getBoundingClientRect().right) + '/' + e.scrollWidth).slice(0, 15).join(' | ')");
        var width = await page.EvaluateAsync<int>("document.documentElement.scrollWidth");
        Assert.True(width <= 375, $"The page is {width} px wide. {wide}");
        await RunningLinkivi.CaptureAsync(page, "membres-telephone");
    }

    [Fact]
    public async Task P4_the_owner_transfers_the_ownership_and_the_journal_shows_it()
    {
        var owner = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, owner, AccountJourneys.NewEmail());
        await owner.GotoAsync("/organization/settings");
        await Assertions.Expect(owner.GetByText("Pour transférer la propriété, il faut d'abord un administrateur actif.")).ToBeVisibleAsync();

        var email = $"marc.{Guid.NewGuid():N}@horizon-sa.test";
        await owner.GotoAsync("/organization/members?invite=true");
        var dialog = owner.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Adresse e-mail").FillAsync(email);
        await dialog.GetByLabel("Administrateur").CheckAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Envoyer l'invitation" }).ClickAsync();
        var marc = await linkivi.NewPageAsync("fr-CH");
        await marc.GotoAsync(linkivi.LastLinkTo(email));
        await marc.GetByLabel("Votre nom").FillAsync("Marc Dubois");
        await marc.GetByLabel("Mot de passe").FillAsync(AccountJourneys.Password);
        await marc.GetByRole(AriaRole.Button, new() { Name = "Créer mon compte et rejoindre" }).ClickAsync();
        await Assertions.Expect(marc).ToHaveURLAsync(new Regex("/$"));

        await owner.GotoAsync("/organization/settings");
        await RunningLinkivi.CaptureAsync(owner, "reglages-propriete");
        await owner.GetByRole(AriaRole.Link, new() { Name = "Transférer la propriété" }).ClickAsync();
        await dialog.GetByLabel("Marc Dubois").CheckAsync();
        await dialog.GetByLabel("Votre mot de passe").FillAsync("mauvais-mot-de-passe");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Transférer" }).ClickAsync();
        await Assertions.Expect(dialog.GetByText("Mot de passe incorrect.")).ToBeVisibleAsync();
        await dialog.GetByLabel("Votre mot de passe").FillAsync(AccountJourneys.Password);
        await RunningLinkivi.CaptureAsync(owner, "reglages-transferer");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Transférer" }).ClickAsync();

        await Assertions.Expect(owner.GetByRole(AriaRole.Status)).ToHaveTextAsync("Marc Dubois est maintenant propriétaire de Horizon SA. Votre rôle est maintenant Administrateur.");
        await Assertions.Expect(owner.Locator(".member-row", new() { HasText = "Marc Dubois" }).Locator(".member-role")).ToHaveTextAsync("Propriétaire");
        await Assertions.Expect(owner.Locator(".member-row", new() { HasText = "Claire Martin" }).Locator(".member-role")).ToHaveTextAsync("Administrateur");

        await owner.GetByRole(AriaRole.Link, new() { Name = "Journal" }).ClickAsync();
        var today = owner.GetByRole(AriaRole.List, new() { Name = "Aujourd'hui" });
        await Assertions.Expect(today.Locator(".journal-row").First).ToContainTextAsync("a transféré la propriété à Marc Dubois");
        await Assertions.Expect(today).ToContainTextAsync("a accepté l'invitation");
        await Assertions.Expect(today).ToContainTextAsync($"a invité {email}");
        await RunningLinkivi.CaptureAsync(owner, "journal");
        await owner.SetViewportSizeAsync(375, 760);
        var wide = await owner.EvaluateAsync<string>("document.documentElement.scrollWidth + ' ' + document.fonts.status + ' ' + Array.from(document.querySelectorAll('*')).filter(e => e.getBoundingClientRect().right > 376 || e.scrollWidth > e.clientWidth + 1).map(e => e.tagName + '.' + e.className + ':' + Math.round(e.getBoundingClientRect().right) + '/' + e.scrollWidth).slice(0, 15).join(' | ')");
        var width = await owner.EvaluateAsync<int>("document.documentElement.scrollWidth");
        Assert.True(width <= 375, $"The page is {width} px wide. {wide}");
        await RunningLinkivi.CaptureAsync(owner, "journal-telephone");
    }
}
