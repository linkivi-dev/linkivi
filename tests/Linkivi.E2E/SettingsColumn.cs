using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>The settings on the left of the window of an application (docs/charte.md, « Choix segmenté »).</summary>
internal static class SettingsColumn
{
    /// <summary>Every group of buttons shown goes to the right edge of its setting, and no text is cut.</summary>
    public static async Task ChoicesFillAsync(IPage page)
    {
        var groups = page.Locator(".modal-body.settings .seg:visible");
        Assert.NotEqual(0, await groups.CountAsync());
        var wrong = await groups.EvaluateAllAsync<string[]>("""
            (groups) => groups.filter((group) => {
              const set = group.closest('.set');
              const edge = set.getBoundingClientRect().right - parseFloat(getComputedStyle(set).paddingRight);
              const cut = [...group.children].some((choice) => choice.scrollWidth > choice.clientWidth + 1);
              return cut || Math.abs(group.getBoundingClientRect().right - edge) > 1;
            }).map((group) => group.innerText)
            """);
        Assert.Empty(wrong);
    }
}
