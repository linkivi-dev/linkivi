namespace Linkivi.Accounts.Contracts;

public interface IAccountPreferences
{
    /// <summary>Saves the interface language on the account (« en », « fr »…).</summary>
    Task SetLanguageAsync(Guid accountId, string culture, CancellationToken cancellationToken = default);

    /// <summary>Saves the interface theme on the account (« system », « light », « dark »).</summary>
    Task SetThemeAsync(Guid accountId, string theme, CancellationToken cancellationToken = default);
}
