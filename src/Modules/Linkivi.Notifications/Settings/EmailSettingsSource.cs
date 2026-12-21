using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Linkivi.Notifications.Settings;

/// <summary>
/// The SMTP server e-mails go through (administration.md, rule 21): <c>Email:Smtp:Host</c> in the server's configuration wins, in
/// rescue; otherwise the console's, read again at most once a minute and at once after « Enregistrer » on this server.
/// </summary>
internal sealed class EmailSettingsSource(IServiceScopeFactory scopes, IOptions<EmailOptions> options, IDataProtectionProvider protection, TimeProvider clock)
{
    public const string Purpose = "Linkivi.Notifications.Smtp";

    private static readonly TimeSpan Life = TimeSpan.FromMinutes(1);

    private readonly IDataProtector protector = protection.CreateProtector(Purpose);
    private (SmtpSettings? Settings, DateTimeOffset At)? cached;

    /// <summary>The server's configuration sets the SMTP server: the console only shows it.</summary>
    public SmtpSettings? Server => options.Value is { Smtp.Host: { Length: > 0 } host } server && !string.IsNullOrWhiteSpace(host)
        ? new SmtpSettings(host.Trim(), server.Smtp.Port, Blank(server.Smtp.UserName), Blank(server.Smtp.Password), server.From)
        : null;

    public async Task<SmtpSettings?> GetAsync(CancellationToken cancellationToken)
    {
        if (Server is { } server)
        {
            return server;
        }

        if (cached is { } kept && clock.GetUtcNow() - kept.At < Life)
        {
            return kept.Settings;
        }

        await using var scope = scopes.CreateAsyncScope();
        var row = await scope.ServiceProvider.GetRequiredService<NotificationsDbContext>().EmailSettings.AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var settings = row is null ? null : new SmtpSettings(row.Host, row.Port, row.UserName, Unprotect(row.Password), row.From);
        cached = (settings, clock.GetUtcNow());
        return settings;
    }

    public void Forget() => cached = null;

    public string Protect(string password) => protector.Protect(password);

    /// <summary>The saved password, or none when it can no longer be read (Data Protection keys lost): it has to be typed again.</summary>
    public string? Unprotect(string? protectedPassword)
    {
        if (protectedPassword is null)
        {
            return null;
        }

        try
        {
            return protector.Unprotect(protectedPassword);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
