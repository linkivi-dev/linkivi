using System.Text.Json.Serialization;

namespace Linkivi.Integrations.Added;

/// <summary>How an added provider is asked for an identity (administration.md, rule 17).</summary>
public enum AddedProtocol
{
    /// <summary>The discovery address gives the others; the identity comes from the identity token.</summary>
    OpenIdConnect,

    /// <summary>Addresses typed by the team; the identity is read in the profile, in the fields it names.</summary>
    OAuth2,
}

/// <summary>
/// A sign-in provider added by the Linkivi team in the console, without code (administration.md, rule 17; ADR 0035): key « custom-&lt;n&gt; »,
/// everything in the database. Its client id and secret are in <see cref="PluggedProvider"/>, like those of a shipped provider. A draft
/// (<see cref="AddedAt"/> null) exists from the first « Tester » until « Ajouter »: never offered on the sign-in page.
/// </summary>
public sealed class AddedProvider
{
    public const string KeyPrefix = "custom-";

    public const int NameMaxLength = 60;

    public const int AddressMaxLength = 500;

    public const int FieldMaxLength = 100;

    public const int LogoMaxBytes = 100 * 1024;

    public required string Key { get; set; }

    public required string Name { get; set; }

    public AddedProtocol Protocol { get; set; }

    /// <summary>OpenID Connect: the address the others were read from.</summary>
    public string? Discovery { get; set; }

    public required string AuthorizeAddress { get; set; }

    public required string TokenAddress { get; set; }

    /// <summary>OAuth 2.0: where the person is read; OpenID Connect: « userinfo », when the identity token has no address.</summary>
    public string? ProfileAddress { get; set; }

    /// <summary>OpenID Connect: the issuer the identity token must carry.</summary>
    public string? Issuer { get; set; }

    /// <summary>OpenID Connect: the provider says it supports PKCE (S256).</summary>
    public bool Pkce { get; set; }

    public string? Scopes { get; set; }

    public string? IdField { get; set; }

    public string? EmailField { get; set; }

    public string? VerifiedField { get; set; }

    public string? NameField { get; set; }

    /// <summary>« image/png » or « image/svg+xml » (cleaned); none: the generic logo.</summary>
    public string? LogoType { get; set; }

    public byte[]? Logo { get; set; }

    public DateTimeOffset? AddedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>The last « Tester »: when, and what was read; <see cref="TestedSubject"/> null when it failed.</summary>
    public DateTimeOffset? TestedAt { get; set; }

    public string? TestedSubject { get; set; }

    public string? TestedEmail { get; set; }

    public bool TestedVerified { get; set; }

    public string? TestedName { get; set; }

    /// <summary>A provider already added: the settings being tested (<see cref="AddedTrial"/>), apart from those in service.</summary>
    [JsonIgnore]
    public string? Trial { get; set; }

    /// <summary>« Ajouter » and « Enregistrer » need a test that read an id and an address (rule 17).</summary>
    [JsonIgnore]
    public bool TestPassed => TestedSubject is { Length: > 0 } && TestedEmail is { Length: > 0 };

    public static bool IsAdded(string? key) => key?.StartsWith(KeyPrefix, StringComparison.Ordinal) == true;
}
