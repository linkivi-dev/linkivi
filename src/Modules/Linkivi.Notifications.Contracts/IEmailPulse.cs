namespace Linkivi.Notifications.Contracts;

/// <summary>Why the last e-mail did not leave.</summary>
public enum EmailTrouble
{
    /// <summary>No sending server is set.</summary>
    NotSet,
    Unreachable,

    /// <summary>The server refused the user name or the password.</summary>
    SignInRefused,

    /// <summary>The server refused the e-mail itself, its address most often.</summary>
    Rejected,
    Other,
}

/// <summary>
/// The e-mails of the last 24 hours in numbers. <paramref name="Trouble"/>: why the last failed one did not leave.
/// <paramref name="Broken"/>: none of the last ones left.
/// </summary>
public sealed record EmailPulse(int Sent, int Failed, EmailTrouble? Trouble, bool Broken);

/// <summary>For the watch of the server (administration.md, rule 34): never an address nor a subject.</summary>
public interface IEmailPulse
{
    Task<EmailPulse> ReadAsync(CancellationToken cancellationToken = default);
}
