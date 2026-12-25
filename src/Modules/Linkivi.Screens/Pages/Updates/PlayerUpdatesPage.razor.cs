using Linkivi.Screens.Updates;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Screens.Pages.Updates;

public sealed partial class PlayerUpdatesPage
{
    public const string FormId = "player-update";

    /// <summary>With more players than this, those up to date are folded.</summary>
    private const int FoldedFrom = 10;

    private IReadOnlyList<PlayerStatus> players = [];
    private IReadOnlyList<Release> releases = [];

    /// <summary>Those that ask for something or were updated a moment ago, then those never connected; and those up to date (rule 65).</summary>
    private List<PlayerStatus> first = [];
    private List<PlayerStatus> settled = [];
    private int late;
    private bool severalZones;

    /// <summary>The Android 9 to 11 whose update the person asked: they must know first (rule 67).</summary>
    private PlayerStatus? confirming;

    private string? error;

    [CascadingParameter]
    private HttpContext? Http { get; set; }

    /// <summary>The window « Nouveautés ».</summary>
    [SupplyParameterFromQuery(Name = "news")]
    private bool News { get; set; }

    /// <summary>The window « Tout mettre à jour ».</summary>
    [SupplyParameterFromQuery(Name = "all")]
    private bool All { get; set; }

    /// <summary>How many players were just asked; the only one is <see cref="StartedScreen"/>.</summary>
    [SupplyParameterFromQuery(Name = "started")]
    private int Started { get; set; }

    [SupplyParameterFromQuery(Name = "screen")]
    private Guid? StartedScreen { get; set; }

    private bool HasNews => releases.Count > 0;

    protected override async Task OnInitializedAsync()
    {
        if (!Access.CanView)
        {
            Navigation.NavigateTo("/organizations");
            return;
        }

        await ReadAsync();
    }

    private async Task ReadAsync()
    {
        players = [.. (await Updates.ListAsync()).OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)];
        first = players.Where(p => p.JustDone || !IsSettled(p)).OrderBy(p => p.Line == PlayerLine.NeverConnected).ToList();
        settled = players.Except(first).ToList();
        late = players.Count(p => p.IsLate);
        severalZones = players.Select(p => p.Zone.Id).Distinct().Count() > 1;
        releases = ReleaseNotes.For(Newest(players), players.Select(p => p.Type).OfType<string>().Where(t => Offered.For(t) is not null).ToHashSet());
    }

    private async Task AskAsync()
    {
        var form = Http?.Request.HasFormContentType == true ? Http.Request.Form : null;
        var asked = form?["Do"].ToString();
        var result = asked == "all"
            ? await Updates.StartAllAsync((form?["Pick"] ?? default).Select(p => Guid.TryParse(p, out var id) ? id : Guid.Empty).ToHashSet())
            : await Updates.StartAsync(Guid.TryParse(asked, out var screen) ? screen : Guid.Empty, form?["Confirmed"].ToString() == "true");
        switch (result.Outcome)
        {
            case AskOutcome.Started:
                Navigation.NavigateTo($"{UpdateWords.Path}?started={result.Count}" + (result.Count == 1 ? $"&screen={result.Player?.ScreenId}" : ""));
                break;
            case AskOutcome.ToConfirm:
                confirming = result.Player;
                break;
            case AskOutcome.Offline:
                error = T["ErrorOffline", result.Player?.Name ?? ""];
                break;
            default:
                error = T["ErrorNothing"];
                break;
        }

        await ReadAsync();
    }

    /// <summary>« Le player de « Accueil » se met à jour. », and the offline screens left aside when all were asked.</summary>
    private string? DoneText
    {
        get
        {
            if (Started <= 0)
            {
                return null;
            }

            if (Started == 1 && players.FirstOrDefault(p => p.ScreenId == StartedScreen) is { } one)
            {
                return T[one.OnDevice ? "StartedOnDevice" : "StartedOne", one.Name];
            }

            var offline = players.Count(p => p.IsLate && p.Line == PlayerLine.Offline);
            return offline == 0 ? T["StartedMany", Started] : $"{T["StartedMany", Started]} {UpdateWords.Count("LeftAside", offline, T)}";
        }
    }

    /// <summary>« Version 1.0.499 · 25 décembre 2026 », or one version per device when the server does not hold the same; the date when the notes say it.</summary>
    private string? Offer
    {
        get
        {
            var offered = players.Where(p => p.Offered is not null).Select(p => (Type: p.Type!, Version: p.Offered!)).Distinct().OrderBy(o => o.Type).ToList();
            if (offered.Select(o => o.Version).Distinct().Count() != 1)
            {
                return offered.Count == 0 ? null : T["Version", string.Join(", ", offered.Select(o => $"{o.Version} ({UpdateWords.Family(o.Type)})"))].Value;
            }

            var version = T["Version", offered[0].Version].Value;
            return ReleaseNotes.DateOf(offered[0].Version) is { } date ? $"{version} · {UpdateWords.Day(date)}" : version;
        }
    }

    private static bool IsSettled(PlayerStatus player) => player.Line is PlayerLine.Current or PlayerLine.Browser or PlayerLine.Store;

    private static string? Newest(IEnumerable<PlayerStatus> among) =>
        among.Select(p => p.Offered).OfType<string>().Distinct().OrderByDescending(v => Version.TryParse(v, out var read) ? read : new Version()).FirstOrDefault();
}
