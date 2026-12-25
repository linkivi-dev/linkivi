namespace Linkivi.Playlists.HtmlPages;

/// <summary>
/// The models a new page starts from (applications.md, rule 141), by group. Each one is <c>wwwroot/page-models/{model}.html</c>, read by
/// src/Linkivi.Player/src/page/models.ts, with its picture in each language (scripts/images-modeles.mjs).
/// </summary>
public static class HtmlModels
{
    public const string Blank = "blank";

    public static readonly IReadOnlyList<(string Group, IReadOnlyList<string> Models)> Groups =
    [
        ("announce", ["announcement", "big-announcement", "countdown", "offer", "notice", "news"]),
        ("greet", ["welcome", "visitors", "hello-world", "clock", "world-clock", "time-of-day"]),
        ("inform", ["schedule", "opening-hours", "directions", "meeting-rooms", "steps", "prices", "departures"]),
        ("figures", ["figures", "curve", "ranking", "goal", "safe-days"]),
        ("team", ["birthdays", "team", "quotes", "quiz", "did-you-know"]),
        ("mood", ["waves", "season", "photo-wall", "bubbles"]),
    ];

    public static bool Has(string model) => model == Blank || Groups.Any(g => g.Models.Contains(model));
}
