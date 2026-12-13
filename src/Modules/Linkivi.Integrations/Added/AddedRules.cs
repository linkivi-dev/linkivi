namespace Linkivi.Integrations.Added;

/// <summary>
/// The rules of the fields of an added provider (administration.md, rule 17): what must be typed, the addresses Linkivi may call
/// (<see cref="SafeAddress"/>), the logo (<see cref="LogoFile"/>), and what a new test is needed for.
/// </summary>
internal static class AddedRules
{
    /// <summary>The fields in error, by name; none when everything can be tested.</summary>
    public static List<string> Check(AddedInput input, bool hasSecret)
    {
        ArgumentNullException.ThrowIfNull(input);
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > AddedProvider.NameMaxLength)
        {
            errors.Add("Name");
        }

        if (input.Protocol == AddedProtocol.OpenIdConnect)
        {
            Address(errors, "Discovery", input.Discovery);
        }
        else
        {
            Address(errors, "Authorize", input.Authorize);
            Address(errors, "Token", input.Token);
            Address(errors, "Profile", input.Profile);
            Field(errors, "IdField", input.IdField, required: true);
            Field(errors, "EmailField", input.EmailField, required: true);
            Field(errors, "VerifiedField", input.VerifiedField, required: false);
            Field(errors, "NameField", input.NameField, required: false);
        }

        if (input.Scopes?.Trim().Length > AddedProvider.FieldMaxLength)
        {
            errors.Add("Scopes");
        }

        if (string.IsNullOrWhiteSpace(input.ClientId) || input.ClientId.Trim().Length > PluggedProvider.IdMaxLength)
        {
            errors.Add("ClientId");
        }

        if (string.IsNullOrEmpty(input.Secret) && !hasSecret)
        {
            errors.Add("Secret");
        }

        if (input.Logo is { } logo && LogoFile.Read(logo) is null)
        {
            errors.Add("Logo");
        }

        return errors;
    }

    /// <summary>Writes what was typed, and what the discovery address gave, on the provider.</summary>
    public static void Apply(AddedProvider row, AddedInput input, Discovered? found)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(input);
        row.Name = input.Name!.Trim();
        row.Protocol = input.Protocol;
        row.Scopes = Blank(input.Scopes);
        if (found is not null)
        {
            (row.Discovery, row.AuthorizeAddress, row.TokenAddress, row.ProfileAddress, row.Issuer, row.Pkce) =
                (SafeAddress.Check(input.Discovery)!.AbsoluteUri, found.Authorize, found.Token, found.UserInfo, found.Issuer, found.Pkce);
            (row.IdField, row.EmailField, row.VerifiedField, row.NameField) = (null, null, null, null);
        }
        else
        {
            (row.Discovery, row.Issuer, row.Pkce) = (null, null, false);
            (row.AuthorizeAddress, row.TokenAddress, row.ProfileAddress) =
                (SafeAddress.Check(input.Authorize)!.AbsoluteUri, SafeAddress.Check(input.Token)!.AbsoluteUri, SafeAddress.Check(input.Profile)!.AbsoluteUri);
            (row.IdField, row.EmailField, row.VerifiedField, row.NameField) =
                (Blank(input.IdField), Blank(input.EmailField), Blank(input.VerifiedField), Blank(input.NameField));
        }

        if (input.Logo is { } logo && LogoFile.Read(logo) is { } kept)
        {
            (row.LogoType, row.Logo) = kept;
        }
    }

    /// <summary>True when the way to ask the provider differs from the one tested: a new test is needed.</summary>
    public static bool Changed(AddedProvider row, AddedInput input)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(input);
        if (row.Protocol != input.Protocol || !Same(row.Scopes, input.Scopes))
        {
            return true;
        }

        return input.Protocol == AddedProtocol.OpenIdConnect
            ? row.Discovery != SafeAddress.Check(input.Discovery)?.AbsoluteUri
            : row.AuthorizeAddress != SafeAddress.Check(input.Authorize)?.AbsoluteUri || row.TokenAddress != SafeAddress.Check(input.Token)?.AbsoluteUri
                || row.ProfileAddress != SafeAddress.Check(input.Profile)?.AbsoluteUri || !Same(row.IdField, input.IdField)
                || !Same(row.EmailField, input.EmailField) || !Same(row.VerifiedField, input.VerifiedField) || !Same(row.NameField, input.NameField);
    }

    private static void Address(List<string> errors, string name, string? value)
    {
        if (SafeAddress.Check(value) is null)
        {
            errors.Add(name);
        }
    }

    private static void Field(List<string> errors, string name, string? value, bool required)
    {
        if ((required && string.IsNullOrWhiteSpace(value)) || value?.Trim().Length > AddedProvider.FieldMaxLength)
        {
            errors.Add(name);
        }
    }

    private static bool Same(string? saved, string? typed) => Blank(saved) == Blank(typed);

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
