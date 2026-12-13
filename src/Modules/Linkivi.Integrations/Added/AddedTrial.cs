using System.Text.Json;
using System.Text.Json.Serialization;

namespace Linkivi.Integrations.Added;

/// <summary>
/// « Tester » on a provider already added (administration.md, rule 17): the settings tried, kept aside in <see cref="AddedProvider.Trial"/>
/// with what the test read. The sign-in of everyone keeps the saved settings until « Enregistrer » takes these; « Annuler » forgets them.
/// <see cref="Secret"/> is protected, null to keep the saved one.
/// </summary>
internal sealed record AddedTrial(AddedProvider Settings, string ClientId, string? Secret, bool SignIn)
{
    private static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public string Write() => JsonSerializer.Serialize(this, Json);

    public static AddedTrial? Read(AddedProvider row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.Trial is { Length: > 0 } text ? JsonSerializer.Deserialize<AddedTrial>(text, Json) : null;
    }

    /// <summary>A detached copy of the settings of <paramref name="row"/>, its own trial left out.</summary>
    public static AddedProvider Copy(AddedProvider row)
    {
        var copy = JsonSerializer.Deserialize<AddedProvider>(JsonSerializer.Serialize(row, Json), Json)!;
        copy.Trial = null;
        return copy;
    }

    /// <summary>Writes the settings tried, and what their test read, on the saved provider.</summary>
    public void Onto(AddedProvider row)
    {
        ArgumentNullException.ThrowIfNull(row);
        var s = Settings;
        (row.Protocol, row.Discovery, row.AuthorizeAddress, row.TokenAddress, row.ProfileAddress, row.Issuer, row.Pkce, row.Scopes) =
            (s.Protocol, s.Discovery, s.AuthorizeAddress, s.TokenAddress, s.ProfileAddress, s.Issuer, s.Pkce, s.Scopes);
        (row.IdField, row.EmailField, row.VerifiedField, row.NameField, row.LogoType, row.Logo) =
            (s.IdField, s.EmailField, s.VerifiedField, s.NameField, s.LogoType, s.Logo);
        (row.TestedAt, row.TestedSubject, row.TestedEmail, row.TestedVerified, row.TestedName) =
            (s.TestedAt, s.TestedSubject, s.TestedEmail, s.TestedVerified, s.TestedName);
    }
}
