using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// Stripe set in Console › Intégrations (administration.md, rule 19; maquette console-integrations-stripe.html) with the fake Stripe: the
/// publishable key is refused, the secret key is tested, then saved, and the Paiement block shows Stripe plugged in test mode.
/// </summary>
[Trait("Category", "E2E")]
[Collection(IntegrationJourneys.Collection)]
public class StripeConsoleTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task The_team_pastes_the_secret_key_of_Stripe_and_the_payment_block_shows_it_in_test_mode()
    {
        var team = await IntegrationJourneys.TeamAsync(linkivi);
        await team.GotoAsync("/console/integrations");
        var payment = team.Locator("[data-block='Payment']");
        await Assertions.Expect(payment).ToContainTextAsync("Stripe");
        await payment.Locator("[data-provider='stripe'] .row-actions a").ClickAsync();

        var dialog = team.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Clé secrète").FillAsync("pk_test_51LinkiviE2E");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Tester" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-stripe-result='Publishable']")).ToContainTextAsync("clé publiable");
        await dialog.GetByLabel("Clé secrète").FillAsync("sk_test_51LinkiviE2E");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Tester à nouveau" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-stripe-result='Accepted']")).ToContainTextAsync("Stripe accepte cette clé.");
        await RunningLinkivi.CaptureAsync(team, "integrations-brancher-stripe");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToContainTextAsync("Stripe");
        await Assertions.Expect(payment.Locator("[data-stripe-mode='test']")).ToHaveTextAsync("Mode test");
        await RunningLinkivi.CaptureAsync(team, "integrations-blocs");
        await team.GotoAsync("/console/integrations?plug=stripe");
        await Assertions.Expect(team.GetByRole(AriaRole.Dialog).Locator("[data-stripe-facts]")).ToContainTextAsync("acct_fake");
        await RunningLinkivi.CaptureAsync(team, "integrations-stripe-branche");
    }
}
