using Linkivi.Screens.Updates;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Screens.Pages.Updates;

public sealed partial class PlayerUpdatesPage
{
    public const string FormId = "player-update";

    private IReadOnlyList<PlayerStatus> players = [];
    private List<PlayerStatus> late = [];
    private (Release? Latest, IReadOnlyList<Release> Before) notes = (null, []);

    /// <summary>The Android 9 to 11 whose update the person asked: they must know first (rule 67).</summary>
    private PlayerStatus? confirming;

    private string? error;

    [CascadingParameter]
    private HttpContext? Http { get; set; }

    [SupplyParameterFromQuery(Name = "show")]
    private string? Show { get; set; }

    /// <summary>The window « Tout mettre à jour ».</summary>
    [SupplyParameterFromQuery(Name = "all")]
    private bool All { get; set; }

    /// <summary>How many players were just asked; the only one is <see cref="StartedScreen"/>.</summary>
    [SupplyParameterFromQuery(Name = "started")]
    private int Started { get; set; }

    [SupplyParameterFromQuery(Name = "screen")]
    private Guid? StartedScreen { get; set; }

    /// <summary>Those to update first; every player when none is.</summary>
    private bool ShowsAll => Show == "all" || (Show != "late" && !players.Any(p => p.IsLate || p.JustDone));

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
        players = await Updates.ListAsync();
        late = players.Where(p => p.IsLate).ToList();
        notes = ReleaseNotes.For(Newest(players), players.Select(p => p.Type).OfType<string>().Where(t => Offered.For(t) is not null).ToHashSet());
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

            var offline = late.Count(p => p.Line == PlayerLine.Offline);
            return offline == 0 ? T["StartedMany", Started] : $"{T["StartedMany", Started]} {UpdateWords.Count("LeftAside", offline, T)}";
        }
    }

    /// <summary>« 5 players concernés : 3 prêts, 1 avec confirmation sur l'appareil, 1 hors ligne ».</summary>
    private string Concerned
    {
        get
        {
            var parts = new (string Key, int Count)[]
            {
                ("PartReady", late.Count(p => p.Ready && !p.OnDevice)),
                ("PartGoing", late.Count(p => p.Busy)),
                ("PartOnDevice", late.Count(p => p.Ready && p.OnDevice)),
                ("PartToConfirm", late.Count(p => p.Line == PlayerLine.ToConfirm)),
                ("PartByHand", late.Count(p => p.Line is PlayerLine.TooOld or PlayerLine.Setup)),
                ("PartOffline", late.Count(p => p.Line == PlayerLine.Offline)),
            };
            var text = string.Join(", ", parts.Where(p => p.Count > 0).Select(p => UpdateWords.Count(p.Key, p.Count, T)));
            var concerned = UpdateWords.Count("Concerned", late.Count, T);
            return text.Length == 0 ? concerned : T["ConcernedParts", concerned, text];
        }
    }

    /// <summary>The date of the version, when its notes say it, then the rest.</summary>
    private string Dated(string? rest)
    {
        var version = Newest(players) is { } newest ? T["Version", newest].Value : null;
        var date = notes.Latest is { } latest ? UpdateWords.Day(latest.Date) : null;
        return string.Join(" · ", new[] { rest is null ? version : null, date, rest }.OfType<string>());
    }

    private static string? Newest(IEnumerable<PlayerStatus> among) =>
        among.Select(p => p.Offered).OfType<string>().Distinct().OrderByDescending(v => Version.TryParse(v, out var read) ? read : new Version()).FirstOrDefault();

    /// <summary>« version 1.0.478 », or one per device when the server does not hold the same.</summary>
    private static string Versions(IEnumerable<PlayerStatus> among)
    {
        var offered = among.Select(p => (p.Type, p.Offered)).Distinct().ToList();
        return offered.Select(o => o.Offered).Distinct().Count() == 1 ? offered[0].Offered!
            : string.Join(", ", offered.Select(o => $"{o.Offered} ({UpdateWords.Family(o.Type!)})"));
    }
}
