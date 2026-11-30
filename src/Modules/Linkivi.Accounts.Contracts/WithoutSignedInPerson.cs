namespace Linkivi.Accounts.Contracts;

/// <summary>
/// Endpoint metadata: the request never needs to know who is signed in (static files, health),
/// so the session is not read from the database.
/// </summary>
public sealed class WithoutSignedInPerson
{
    public static WithoutSignedInPerson Instance { get; } = new();

    private WithoutSignedInPerson()
    {
    }
}
