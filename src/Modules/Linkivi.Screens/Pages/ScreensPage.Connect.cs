using Microsoft.AspNetCore.Components;

namespace Linkivi.Screens.Pages;

/// <summary>« Connecter un écran » on the Screens page (spec ecrans.md, rules 2 to 3 ter).</summary>
public sealed partial class ScreensPage
{
    private ConnectOptions connectOptions = new(new Dictionary<Guid, string>(), new Dictionary<Guid, PlaylistLook>());
    private ScreenDetails? connected;

    /// <summary>The screen just connected: the window confirms it (rule 3 ter).</summary>
    [SupplyParameterFromQuery(Name = "connected")]
    private Guid? ConnectedId { get; set; }

    /// <summary>« Connecter un autre écran » keeps the zone, the playlist and the format of the one just connected.</summary>
    [SupplyParameterFromQuery(Name = "keep-zone")]
    private Guid? KeptZone { get; set; }

    [SupplyParameterFromQuery(Name = "keep-playlist")]
    private Guid? KeptPlaylist { get; set; }

    [SupplyParameterFromQuery(Name = "keep-portrait")]
    private bool KeptPortrait { get; set; }

    /// <summary>The code of the QR code on the device's code screen (players.md, rule 5 bis): typed already, then checked.</summary>
    [SupplyParameterFromQuery(Name = "code")]
    private string? ScannedCode { get; set; }

    private string? ConnectCode => Form("Input.Code") ?? (ScannedCode is { Length: 6 } code && code.All(char.IsAsciiDigit) ? code : null);

    private Guid ConnectZone => PostedZone ?? (KeptZone is { } kept && choices.Zones.Any(z => z.Id == kept) ? kept : choices.Zones[0].Id);

    private string ConnectName => Form("Input.Name") ?? connectOptions.Names.GetValueOrDefault(ConnectZone) ?? T["DefaultName"].Value;

    private ScreenShape ConnectShape => PostedShape ?? (KeptPortrait ? new ScreenShape(ScreenOrientation.Portrait, ScreenRotation.Clockwise) : ScreenShape.Landscape);

    private async Task ReadConnectionAsync()
    {
        if (ConnectOpen && CanConnect)
        {
            connectOptions = await Connection.OptionsAsync();
            if (await Connection.FullAsync())
            {
                dialogError = T["PlanScreens"];
            }
        }
        else if (ConnectedId is { } id)
        {
            connected = await Screens.FindAsync(id);
        }
    }

    private async Task ConnectAsync()
    {
        var (outcome, id) = await Connection.ConnectAsync(Form("Input.Code"), Form("Input.Name"), PostedZone ?? Guid.Empty, PostedPlaylist, PostedShape);
        if (outcome == ScreenOutcome.Done)
        {
            Navigation.NavigateTo($"/screens?connected={id}");
            return;
        }

        Explain(outcome);
    }

    /// <summary>« Remplacer l'appareil » (rules 10 bis to 10 quater): back in the window of the screen, with a message.</summary>
    private async Task ReplaceAsync()
    {
        if (selected is null)
        {
            return;
        }

        var outcome = await Connection.ReplaceAsync(selected.Id, Form("Input.Code"));
        if (outcome == ScreenOutcome.Done)
        {
            Navigation.NavigateTo($"/screens?open={selected.Id}&done=Replaced");
            return;
        }

        Explain(outcome);
    }

    /// <summary>Offline for more than a day: the details of the device suggest replacing it (rule 10 bis).</summary>
    private bool ReplaceSuggested(ScreenDetails screen) =>
        screen.State == ScreenState.Offline && screen.Device.LastSeenAt is { } seen && now - seen > TimeSpan.FromDays(1);

    private static string ConnectAgain(ScreenDetails screen) =>
        $"/screens?connect=true&keep-zone={screen.ZoneId}" + (screen.PlaylistId is { } playlist ? $"&keep-playlist={playlist}" : "") + (screen.Shape.IsPortrait ? "&keep-portrait=true" : "");
}
