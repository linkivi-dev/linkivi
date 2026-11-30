namespace Linkivi.Accounts.Contracts;

public interface IAccountPreferences
{
    /// <summary>Saves the interface language on the account (« en », « fr »…).</summary>
    Task SetLanguageAsync(Guid accountId, string culture, CancellationToken cancellationToken = default);
}
