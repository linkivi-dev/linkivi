using Linkivi.Integrations.Console;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Integrations.Pages;

/// <summary>
/// The values the window shows: those saved, or those just posted. <see cref="Secret"/> is only what was typed or the key file chosen
/// in this request, never a saved secret (rule 12).
/// </summary>
public sealed record PlugValues(string? ClientId, string? Secret, string? TeamId, string? KeyId, bool SignIn, bool Apps)
{
    /// <summary>Never the secret (rule 12).</summary>
    public override string ToString() => $"{nameof(PlugValues)} {{ ClientId = {ClientId} }}";

    public static PlugValues Of(ProviderLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return new(line.Row?.ClientId, null, line.Row?.TeamId, line.Row?.KeyId, line.SignInOn, line.AppsOn);
    }

    public static PlugValues Posted(IFormCollection form, string? key)
    {
        ArgumentNullException.ThrowIfNull(form);
        return new(Text(form["ClientId"]), key ?? Text(form["Secret"]), Text(form["TeamId"]), Text(form["KeyId"]), form["SignIn"] == "on", form["Apps"] == "on");
    }

    private static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
