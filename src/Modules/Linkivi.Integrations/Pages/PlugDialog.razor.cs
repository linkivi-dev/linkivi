using Linkivi.Integrations.Console;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Integrations.Pages;

/// <summary>What the window posts, and what it answers: the provider's verdict, or back to the list once saved.</summary>
public sealed partial class PlugDialog
{
    /// <summary>The largest private key accepted: a .p8 is about 250 bytes.</summary>
    private const int MaxKeyBytes = 10_000;

    [Inject]
    private ProviderSettings Settings { get; set; } = null!;

    [Inject]
    private NavigationManager Navigation { get; set; } = null!;

    [CascadingParameter]
    private HttpContext? Http { get; set; }

    [Parameter, EditorRequired]
    public ProviderDetails Details { get; set; } = null!;

    /// <summary>The list, which the window closes back to.</summary>
    [Parameter, EditorRequired]
    public string Back { get; set; } = "";

    /// <summary>« Remplacer » was clicked: an empty field for a new secret.</summary>
    [Parameter]
    public bool Replace { get; set; }

    private PlugValues values = null!;
    private SaveResult? outcome;
    private string? pending;
    private bool storedOnly;
    private string callback = "";
    private string? appsCallback;

    private ProviderLine Line => Details.Line;

    private ShippedProvider Provider => Line.Provider;

    private ProviderState State => Line.State;

    private bool CanUnplug => State is ProviderState.Plugged or ProviderState.Refused;

    private string AppsHint => Line.IsPlugged && Provider.Applications.Count > 0
        ? Line.Companies == 1 ? T["AppsUsedOne"].Value : T["AppsUsedMany", Line.Companies].Value
        : T["AppsHint", Provider.AppNames ?? ""].Value;

    private string? Message => outcome switch
    {
        null => null,
        { Outcome: SaveOutcome.Saved } => T[CanUnplug && storedOnly && values.ClientId == Line.Row?.ClientId ? "AcceptedSaved" : "Accepted", Provider.Name].Value,
        { Outcome: SaveOutcome.Refused } refused => T["Refused", Provider.Name, refused.Check?.Message ?? ""].Value,
        { Outcome: SaveOutcome.Unreachable } unreachable => T["Unreachable", Provider.Name, unreachable.Check?.Message ?? ""].Value,
        { Outcome: SaveOutcome.Missing } => T[Provider.IsApple ? "MissingApple" : "Missing"].Value,
        _ => null,
    };

    protected override void OnInitialized()
    {
        var request = Http?.Request;
        var origin = request is null ? "" : $"{request.Scheme}://{request.Host}{request.PathBase}";
        callback = Details is null || request is null ? "" : Settings.Callback(Provider, origin);
        appsCallback = Details is null || request is null ? null : Settings.AppsCallback(Provider, origin);
        values ??= PlugValues.Of(Line);
    }

    private async Task SubmitAsync()
    {
        if (Http?.Request is not { HasFormContentType: true } request)
        {
            return;
        }

        var form = request.Form;
        var key = await ReadKeyAsync(form.Files.GetFile("KeyFile"));
        values = PlugValues.Posted(form, key);
        var secret = values.Secret ?? Settings.Unseal(form["Pending"]);
        var input = new ProviderInput(values.ClientId, secret, values.TeamId, values.KeyId, values.SignIn, values.Apps);
        var origin = $"{request.Scheme}://{request.Host}{request.PathBase}";
        if (form["Do"] == "save")
        {
            outcome = await Settings.SaveAsync(Provider.Key, input, origin);
            if (outcome.Outcome is SaveOutcome.Plugged or SaveOutcome.Saved)
            {
                Navigation.NavigateTo($"{Back}?done={(outcome.Outcome == SaveOutcome.Plugged ? "plugged" : "saved")}&key={Provider.Key}");
                return;
            }
        }
        else
        {
            outcome = await Settings.TestAsync(Provider.Key, input, origin);
        }

        storedOnly = secret is null;
        pending = secret is not null && outcome.Outcome is SaveOutcome.Saved or SaveOutcome.Unreachable ? Settings.Seal(secret) : null;
    }

    private static async Task<string?> ReadKeyAsync(IFormFile? file)
    {
        if (file is null || file.Length is 0 or > MaxKeyBytes)
        {
            return null;
        }

        using var reader = new StreamReader(file.OpenReadStream());
        return await reader.ReadToEndAsync();
    }
}
