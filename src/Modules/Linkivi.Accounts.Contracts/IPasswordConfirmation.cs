namespace Linkivi.Accounts.Contracts;

public enum PasswordCheck { Correct, Wrong, LockedOut }

/// <summary>
/// Asks the signed-in person to type their password again before a weighty action (transferring
/// an organization). Wrong attempts count towards the account's lockout, as at sign-in.
/// </summary>
public interface IPasswordConfirmation
{
    Task<PasswordCheck> CheckAsync(Guid accountId, string? password, CancellationToken cancellationToken = default);
}
