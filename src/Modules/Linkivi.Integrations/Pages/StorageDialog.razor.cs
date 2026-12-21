using Linkivi.Integrations.Console;
using Linkivi.Integrations.Storage;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Integrations.Pages;

/// <summary>What the window of the object store posts: test, save, move, pause, unplug; back to the list once saved or unplugged.</summary>
public sealed partial class StorageDialog
{
    [Inject]
    private StorageSettings Settings { get; set; } = null!;

    [Inject]
    private ProviderSettings Providers { get; set; } = null!;

    [Inject]
    private NavigationManager Navigation { get; set; } = null!;

    [CascadingParameter]
    private HttpContext? Http { get; set; }

    [Parameter, EditorRequired]
    public StorageFacts Facts { get; set; } = null!;

    [Parameter, EditorRequired]
    public string Back { get; set; } = "";

    [Parameter]
    public bool Replace { get; set; }

    private StorageResult? outcome;
    private string? pending;
    private StorageFieldValues input = new();

    /// <summary>The keys are typed: not plugged yet, or « Remplacer la clé »; never while the server's configuration gives them.</summary>
    private bool Editing => Facts.State == ProviderState.NotPlugged || (Facts.State == ProviderState.Plugged && (Replace || outcome is not null));

    private bool Failed => outcome is { Verdict: not (StorageVerdict.Accepted or StorageVerdict.Plugged or StorageVerdict.Saved) };

    private string? Message => outcome?.Verdict switch
    {
        null => null,
        StorageVerdict.Accepted => T["Accepted"].Value,
        StorageVerdict.Refused or StorageVerdict.Failed => T[outcome.Verdict.ToString(), outcome.Message ?? "—"].Value,
        var verdict => T[verdict.ToString()!].Value,
    };

    protected override void OnInitialized()
    {
        input = Facts.IsPlugged
            ? new StorageFieldValues { Address = Facts.Address ?? "", Region = Facts.Region ?? "", Bucket = Facts.Bucket ?? "", AccessKey = Facts.AccessKey ?? "" }
            : new StorageFieldValues();
    }

    private async Task SubmitAsync()
    {
        if (Http?.Request is not { HasFormContentType: true } request || Facts.State == ProviderState.Server && request.Form["Do"].ToString() is not ("move" or "pause"))
        {
            return;
        }

        var form = request.Form;
        switch (form["Do"].ToString())
        {
            case "move":
                await Settings.StartMoveAsync();
                Navigation.NavigateTo($"{Back}?plug={MediaStoreKeysReader.Key}");
                return;
            case "pause":
                await Settings.PauseMoveAsync();
                Navigation.NavigateTo($"{Back}?plug={MediaStoreKeysReader.Key}");
                return;
            case "unplug":
                if (await Settings.UnplugAsync())
                {
                    Navigation.NavigateTo($"{Back}?done=unplugged&key={MediaStoreKeysReader.Key}");
                }

                return;
        }

        input = StorageFieldValues.From(form);
        var typedSecret = string.IsNullOrWhiteSpace(form["SecretKey"]) ? Providers.Unseal(form["Pending"]) : form["SecretKey"].ToString().Trim();
        var typed = new StorageInput(input.Address, input.Region, input.Bucket, input.AccessKey, typedSecret);
        if (form["Do"] == "save")
        {
            outcome = await Settings.SaveAsync(typed);
            if (outcome.Verdict is StorageVerdict.Plugged or StorageVerdict.Saved)
            {
                Navigation.NavigateTo($"{Back}?done={(outcome.Verdict == StorageVerdict.Plugged ? "plugged" : "saved")}&key={MediaStoreKeysReader.Key}");
                return;
            }
        }
        else
        {
            outcome = await Settings.TestAsync(typed);
        }

        pending = typedSecret is not null && outcome.Verdict == StorageVerdict.Accepted ? Providers.Seal(typedSecret) : null;
    }
}

/// <summary>The fields of the window, as typed; Infomaniak's address and region at first.</summary>
public sealed class StorageFieldValues
{
    public const string InfomaniakAddress = "https://s3.pub1.infomaniak.cloud/";

    public string Address { get; set; } = InfomaniakAddress;

    public string Region { get; set; } = Storage.MediaStoreKeysReader.DefaultRegion;

    public string Bucket { get; set; } = "";

    public string AccessKey { get; set; } = "";

    public bool IsInfomaniak => Address.Contains("infomaniak.cloud", StringComparison.OrdinalIgnoreCase);

    /// <summary>« Infomaniak Public Cloud » takes its own address and region; « Autre compatible S3 » the typed ones.</summary>
    public static StorageFieldValues From(IFormCollection form)
    {
        var infomaniak = form["Provider"] != "other";
        return new StorageFieldValues
        {
            Address = infomaniak ? InfomaniakAddress : form["Address"].ToString().Trim(),
            Region = infomaniak ? Storage.MediaStoreKeysReader.DefaultRegion : form["Region"].ToString().Trim(),
            Bucket = form["Bucket"].ToString().Trim(),
            AccessKey = form["AccessKey"].ToString().Trim(),
        };
    }
}
