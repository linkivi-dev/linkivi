using Linkivi.Organizations.Contracts;
using Linkivi.Ui;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Organizations.Management;

internal sealed record SettingsValues(string Name, string TimeZone, int DefaultContentSeconds, string? Language = null);

/// <summary>Name, time zone, default content duration and language of the screens of the current organization (rules 1, 4 and 4 ter).</summary>
internal sealed class OrganizationSettings(OrganizationsDbContext db, OrganizationAccess access)
{
    public async Task<SettingsValues> GetAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        return await db.Organizations
            .Select(o => new SettingsValues(o.Name, o.TimeZone, o.DefaultContentSeconds, o.Language))
            .SingleAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The code of the screens' hidden settings (rule 4 bis).</summary>
    public async Task<string> ScreenSettingsCodeAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        return await db.Organizations.Select(o => o.ScreenSettingsCode).SingleAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Draws a new code, always different from the previous one; the screens get it at their next contact.</summary>
    public async Task<string> ChangeScreenSettingsCodeAsync(CancellationToken cancellationToken = default)
    {
        access.Demand();
        var organization = await db.Organizations.SingleAsync(cancellationToken).ConfigureAwait(false);
        var code = ScreenSettingsCodes.New();
        while (code == organization.ScreenSettingsCode)
        {
            code = ScreenSettingsCodes.New();
        }

        organization.ScreenSettingsCode = code;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return code;
    }

    public async Task SaveAsync(SettingsValues values, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        access.Demand();
        var name = values.Name.Trim();
        if (name.Length is 0 or > IOrganizationDirectory.NameMaxLength
            || !TimeZones.IsKnown(values.TimeZone)
            || (values.Language is not null && !Cultures.IsSupported(values.Language))
            || values.DefaultContentSeconds is < Organization.ContentSecondsMin or > Organization.ContentSecondsMax)
        {
            throw new ArgumentException("The organization settings are not valid.", nameof(values));
        }

        var organization = await db.Organizations.SingleAsync(cancellationToken).ConfigureAwait(false);
        organization.Name = name;
        organization.TimeZone = values.TimeZone;
        organization.DefaultContentSeconds = values.DefaultContentSeconds;
        organization.Language = values.Language?.ToLowerInvariant() ?? organization.Language;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
