using Linkivi.Integrations.Added;
using Linkivi.Integrations.Contracts;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Integrations.Pages;

/// <summary>What the window posts: « Tester » goes to the provider, « Ajouter » or « Enregistrer » back to the list, « Annuler » forgets a draft.</summary>
public sealed partial class AddDialog
{
    [Inject]
    private AddedSettings Settings { get; set; } = null!;

    [Inject]
    private IIntegrations Integrations { get; set; } = null!;

    [Inject]
    private NavigationManager Navigation { get; set; } = null!;

    [CascadingParameter]
    private HttpContext? Http { get; set; }

    /// <summary>The provider shown; null for a new one, whose key is <see cref="Key"/>.</summary>
    [Parameter]
    public AddedDetails? Details { get; set; }

    [Parameter, EditorRequired]
    public string Key { get; set; } = "";

    /// <summary>The list, which the window closes back to.</summary>
    [Parameter, EditorRequired]
    public string Back { get; set; } = "";

    private AddValues values = AddValues.Empty;
    private IReadOnlyCollection<string> errors = [];
    private AddedOutcome? outcome;
    private string callback = "";

    private bool Added => Details?.Row.AddedAt is not null;

    private bool CanAdd => Details?.Row.TestPassed == true;

    protected override void OnInitialized()
    {
        var request = Http?.Request;
        callback = request is null ? "" : Integrations.Callback(Key, $"{request.Scheme}://{request.Host}{request.PathBase}");
        if (Details is { } details && outcome is null)
        {
            values = AddValues.Of(details);
        }
    }

    private async Task SubmitAsync()
    {
        if (Http?.Request is not { HasFormContentType: true } request)
        {
            return;
        }

        var form = request.Form;
        if (form["Do"] == "cancel")
        {
            await Settings.CancelAsync(Key);
            Navigation.NavigateTo(Back);
            return;
        }

        values = AddValues.Posted(form, Added);
        var secret = form["Secret"].ToString() is { Length: > 0 } typed ? typed : null;
        var input = values.Input(Key, secret, await ReadLogoAsync(form.Files.GetFile("Logo")));
        var result = form["Do"] == "test" ? await Settings.TestAsync(input) : await Settings.SaveAsync(input);
        (outcome, errors) = (result.Outcome, result.Fields);
        switch (result.Outcome)
        {
            case AddedOutcome.Testing:
                Navigation.NavigateTo($"/login/provider/{Uri.EscapeDataString(result.Key!)}?test=true");
                break;
            case AddedOutcome.Added or AddedOutcome.Saved:
                Navigation.NavigateTo($"{Back}?done={(result.Outcome == AddedOutcome.Added ? "added" : "saved")}&key={Uri.EscapeDataString(result.Key!)}");
                break;
        }
    }

    /// <summary>The file chosen, cut one byte past the limit so that a larger one is refused.</summary>
    private static async Task<byte[]?> ReadLogoAsync(IFormFile? file)
    {
        if (file is null || file.Length == 0)
        {
            return null;
        }

        await using var stream = file.OpenReadStream();
        var bytes = new byte[Math.Min(file.Length, AddedProvider.LogoMaxBytes + 1)];
        await stream.ReadExactlyAsync(bytes);
        return bytes;
    }
}
