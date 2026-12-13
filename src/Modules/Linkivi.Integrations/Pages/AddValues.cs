using Linkivi.Integrations.Added;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Integrations.Pages;

/// <summary>The texts of « Ajouter un fournisseur » (administration.md, rule 17).</summary>
public sealed class AddedText;

/// <summary>
/// What the window of an added provider shows: the saved values, or those just posted. The secret is never among them; the logo is the file
/// chosen in this request.
/// </summary>
public sealed record AddValues(
    string? Name, AddedProtocol Protocol, string? Discovery, string? Authorize, string? Token, string? Profile, string? Scopes, string? IdField,
    string? EmailField, string? VerifiedField, string? NameField, string? ClientId, bool SignIn)
{
    public static AddValues Empty { get; } = new(null, AddedProtocol.OpenIdConnect, null, null, null, null, null, "id", "email", null, "name", null, true);

    public static AddValues Of(AddedDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        var row = details.Row;
        var oauth = row.Protocol == AddedProtocol.OAuth2;
        return new(row.Name, row.Protocol, row.Discovery, oauth ? row.AuthorizeAddress : null, oauth ? row.TokenAddress : null, oauth ? row.ProfileAddress : null,
            row.Scopes, row.IdField ?? "id", row.EmailField ?? "email", row.VerifiedField, row.NameField ?? "name", details.ClientId, details.SignInOn);
    }

    public static AddValues Posted(IFormCollection form, bool added)
    {
        ArgumentNullException.ThrowIfNull(form);
        return new(Text(form["Name"]), form["Protocol"] == nameof(AddedProtocol.OAuth2) ? AddedProtocol.OAuth2 : AddedProtocol.OpenIdConnect,
            Text(form["Discovery"]), Text(form["Authorize"]), Text(form["Token"]), Text(form["Profile"]), Text(form["Scopes"]), Text(form["IdField"]),
            Text(form["EmailField"]), Text(form["VerifiedField"]), Text(form["NameField"]), Text(form["ClientId"]), !added || form["SignIn"] == "on");
    }

    internal AddedInput Input(string? key, string? secret, byte[]? logo) =>
        new(key, Name, Protocol, Discovery, Authorize, Token, Profile, Scopes, IdField, EmailField, VerifiedField, NameField, ClientId, secret, logo, SignIn);

    private static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
