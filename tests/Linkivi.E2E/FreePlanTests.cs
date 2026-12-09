using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>The Free offer as a person sees it (facturation.md, rules 3 and 4): the gauge of the media library, scenes locked.</summary>
[Trait("Category", "E2E")]
public class FreePlanTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task A_free_company_sees_its_media_gauge_and_finds_scenes_locked()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        var email = AccountJourneys.NewEmail();
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, email);
        await linkivi.GiveOfferAsync(email, "Free");

        await PlaylistTests.ImportAsync(page, ("Façade.jpg", SKColors.SteelBlue));
        var gauge = page.Locator("[data-plan-gauge]");
        await Assertions.Expect(gauge).ToContainTextAsync("Offre Free");
        await Assertions.Expect(gauge).ToContainTextAsync("1 média sur 30");
        await Assertions.Expect(gauge).ToContainTextAsync(new Regex(@"sur 150 Mo"));
        await RunningLinkivi.CaptureAsync(page, "offre-free-medias");

        var scenes = page.GetByRole(AriaRole.Navigation, new() { Name = "Menu principal" }).GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^Scènes") });
        await Assertions.Expect(scenes.Locator(".nav-lock")).ToBeVisibleAsync();
        await scenes.ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/scenes$"));
        await Assertions.Expect(page.Locator("[data-scenes-locked]")).ToContainTextAsync("Les scènes viennent avec l'offre Essentiel");
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Nouvelle scène" })).ToHaveCountAsync(0);
        await RunningLinkivi.CaptureAsync(page, "offre-free-scenes");
    }
}
