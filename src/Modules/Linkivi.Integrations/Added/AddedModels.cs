namespace Linkivi.Integrations.Added;

/// <summary>
/// What « Ajouter un fournisseur » posts (administration.md, rule 17). <see cref="Secret"/> is null to keep the saved one; <see cref="Logo"/>
/// is the file chosen in this request, if any.
/// </summary>
internal sealed record AddedInput(
    string? Key, string? Name, AddedProtocol Protocol, string? Discovery, string? Authorize, string? Token, string? Profile, string? Scopes,
    string? IdField, string? EmailField, string? VerifiedField, string? NameField, string? ClientId, string? Secret, byte[]? Logo, bool SignIn)
{
    /// <summary>Never the secret.</summary>
    public override string ToString() => $"{nameof(AddedInput)} {{ Key = {Key}, Name = {Name} }}";
}

internal enum AddedOutcome
{
    /// <summary>Saved as typed: the browser goes to the test sign-in.</summary>
    Testing,

    /// <summary>« Ajouter »: offered on the sign-in page from now on.</summary>
    Added,

    /// <summary>« Enregistrer » of a provider already added.</summary>
    Saved,

    /// <summary>No successful test, or the settings changed since: test first.</summary>
    NeedsTest,

    /// <summary>A field is missing or wrong: see the errors.</summary>
    Invalid,

    /// <summary>The discovery address gave nothing usable.</summary>
    DiscoveryFailed,

    /// <summary>Another member of the team took this key at the same moment: open the window again.</summary>
    Busy,
}

/// <summary>The answer, with the key of the provider and the fields in error (« Name », « Discovery », « Token »…).</summary>
internal sealed record AddedResult(AddedOutcome Outcome, string? Key = null, IReadOnlyCollection<string>? Errors = null)
{
    public IReadOnlyCollection<string> Fields => Errors ?? [];
}

/// <summary>A line of the group « Ajoutés par l'équipe »: the provider, whether it is offered, and since when.</summary>
public sealed record AddedLine(AddedProvider Row, bool SignInOn);

/// <summary>
/// The window of an added provider or of a draft: the saved values, and whether its client id and secret are saved; <see cref="Trying"/>
/// when they are those of a trial, not yet in service.
/// </summary>
public sealed record AddedDetails(AddedProvider Row, string? ClientId, bool HasSecret, bool SignInOn, int Identities, bool Trying = false);
