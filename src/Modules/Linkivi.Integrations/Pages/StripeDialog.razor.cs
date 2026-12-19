using Linkivi.Integrations.Console;
using Linkivi.Integrations.Payments;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Integrations.Pages;

/// <summary>What the window of Stripe posts, and Stripe's verdict; back to the list once saved.</summary>
public sealed partial class StripeDialog
{
    [Inject]
    private StripeSettings Settings { get; set; } = null!;

    [Inject]
    private ProviderSettings Providers { get; set; } = null!;

    [Inject]
    private NavigationManager Navigation { get; set; } = null!;

    [CascadingParameter]
    private HttpContext? Http { get; set; }

    [Parameter, EditorRequired]
    public ProviderDetails Details { get; set; } = null!;

    [Parameter, EditorRequired]
    public StripeFacts Facts { get; set; } = null!;

    [Parameter, EditorRequired]
    public string Back { get; set; } = "";

    [Parameter]
    public bool Replace { get; set; }

    private StripeResult? outcome;
    private string? pending;
    private string callback = "";

    private ShippedProvider Provider => Details.Line.Provider;

    private ProviderState State => Details.Line.State;

    private bool Plugged => State != ProviderState.NotPlugged;

    private bool Failed => outcome?.Verdict is StripeVerdict.Refused or StripeVerdict.Unreachable or StripeVerdict.Publishable or StripeVerdict.NotSecret;

    private string? KeyError => outcome?.Verdict switch
    {
        StripeVerdict.Publishable => T["KeyPublishable"].Value,
        StripeVerdict.NotSecret => T["KeyNotSecret"].Value,
        StripeVerdict.Missing => T["StripeMissing"].Value,
        _ => null,
    };

    private string MessageClass => outcome?.Verdict switch
    {
        StripeVerdict.Accepted when outcome.Changes => "alert-warn",
        StripeVerdict.Accepted => "alert-success",
        StripeVerdict.WebhookMissing => "alert-warn",
        _ => "alert-error",
    };

    private string? Message => outcome switch
    {
        null => null,
        { Verdict: StripeVerdict.Accepted, Changes: true } r => T["StripeChange", Mode(r.Live)].Value,
        { Verdict: StripeVerdict.Accepted } r => T["StripeAccepted", r.AccountName ?? "", r.AccountId ?? "", Mode(r.Live)].Value,
        { Verdict: StripeVerdict.Refused } r => T["StripeRefused", r.Message ?? ""].Value,
        { Verdict: StripeVerdict.Unreachable } r => T["StripeUnreachable", r.Message ?? ""].Value,
        { Verdict: StripeVerdict.Blocked } r => T["StripeBlocked", r.Running == 1 ? T["CompaniesPayOne"].Value : T["CompaniesPayMany", r.Running].Value].Value,
        { Verdict: StripeVerdict.WebhookMissing } => T["WebhookMissing"].Value,
        _ => null,
    };

    private string NoticeText => Facts.LastNoticeAt is { } at
        ? T["LastNotice", ProviderWords.Day(at, T), ProviderWords.Hour(at)].Value
        : T["NoNotice"].Value;

    protected override void OnInitialized()
    {
        var request = Http?.Request;
        callback = request is null ? "" : Providers.Callback(Provider, $"{request.Scheme}://{request.Host}{request.PathBase}");
    }

    private static string AccountText(string? name, string? id) => name is null || name == id ? id ?? "—" : $"{name} · {id}";

    private string Mode(bool live) => T[live ? "ModeLiveLong" : "ModeTestLong"].Value;

    private async Task SubmitAsync()
    {
        if (Http?.Request is not { HasFormContentType: true } request || State == ProviderState.Server)
        {
            return;
        }

        var form = request.Form;
        var typed = string.IsNullOrWhiteSpace(form["Secret"]) ? Providers.Unseal(form["Pending"]) : form["Secret"].ToString().Trim();
        if (form["Do"] == "save")
        {
            outcome = await Settings.SaveAsync(typed, $"{request.Scheme}://{request.Host}{request.PathBase}");
            if (outcome.Verdict is StripeVerdict.Plugged or StripeVerdict.Accepted)
            {
                Navigation.NavigateTo($"{Back}?done={(outcome.Verdict == StripeVerdict.Plugged ? "plugged" : "saved")}&key={Provider.Key}");
                return;
            }
        }
        else
        {
            outcome = await Settings.TestAsync(typed);
        }

        pending = typed is not null && outcome.Verdict is StripeVerdict.Accepted ? Providers.Seal(typed) : null;
    }
}
