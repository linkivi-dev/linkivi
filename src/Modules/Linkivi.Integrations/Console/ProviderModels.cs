using Linkivi.Integrations.Checks;

namespace Linkivi.Integrations.Console;

/// <summary>Where a provider stands in the console (rule 10, maquette frame 1).</summary>
public enum ProviderState
{
    NotPlugged,
    Plugged,

    /// <summary>Plugged, but the provider refused the saved credentials at the last test.</summary>
    Refused,

    /// <summary>The server's configuration gives the credentials (rule 16).</summary>
    Server,
}

/// <summary>A line of the console: the provider, its state, its switches, and the companies that installed its applications.</summary>
public sealed record ProviderLine(ShippedProvider Provider, ProviderState State, PluggedProvider? Row, int Companies)
{
    public bool SignInOn => Provider.SignIn && (Row?.SignInOn ?? true);

    public bool AppsOn => Provider.Apps && (Row?.AppsOn ?? true);

    public bool IsPlugged => State != ProviderState.NotPlugged;
}

/// <summary>The window of a provider: its line, its server credentials if any, and its journal, newest first.</summary>
public sealed record ProviderDetails(ProviderLine Line, string? ServerClientId, IReadOnlyList<ProviderEvent> Events);

/// <summary>
/// What the window posts. <see cref="Secret"/> is null to keep the saved one; for Apple it is the private key (.p8), with
/// <see cref="TeamId"/> and <see cref="KeyId"/>.
/// </summary>
internal sealed record ProviderInput(string? ClientId, string? Secret, string? TeamId, string? KeyId, bool SignIn, bool Apps)
{
    /// <summary>Never the secret (rule 12).</summary>
    public override string ToString() => $"{nameof(ProviderInput)} {{ ClientId = {ClientId} }}";
}

internal enum SaveOutcome
{
    /// <summary>Plugged for the first time.</summary>
    Plugged,

    /// <summary>Changed: switches, client id or secret.</summary>
    Saved,

    /// <summary>A field is empty: nothing asked to the provider.</summary>
    Missing,

    /// <summary>Apple's file is not a private key.</summary>
    KeyInvalid,

    Refused,
    Unreachable,
}

internal sealed record SaveResult(SaveOutcome Outcome, CheckResult? Check = null);
