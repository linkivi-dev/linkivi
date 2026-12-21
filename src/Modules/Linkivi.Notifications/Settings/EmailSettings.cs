using Linkivi.Accounts.Contracts;
using Linkivi.Notifications.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Linkivi.Notifications.Settings;

/// <summary>Where the e-mails' SMTP server comes from (administration.md, rule 21).</summary>
internal enum EmailSource
{
    None,
    Console,
    Server,
}

/// <summary>What Console › E-mails shows: never the password, only whether one is saved.</summary>
internal sealed record EmailSettingsView(
    bool Fake, EmailSource Source, string? Host, int Port, string? UserName, string? From, bool HasPassword, DateTimeOffset? SavedAt, string? SavedBy);

/// <summary>What the page posts; the port as typed. An empty password keeps the saved one.</summary>
internal sealed class EmailInput
{
    public string? Host { get; set; }

    public string? Port { get; set; }

    public string? UserName { get; set; }

    public string? Password { get; set; }

    public string? From { get; set; }

    public string? To { get; set; }

    public string? Action { get; set; }
}

internal enum EmailOutcome
{
    Done,
    HostInvalid,
    PortInvalid,
    FromInvalid,
    PasswordMissing,
    ToInvalid,
    ServerSet,
    Failed,
}

internal sealed record EmailResult(EmailOutcome Outcome, SmtpFailure? Failure = null);

/// <summary>
/// Console › E-mails (administration.md, rule 21), for the Linkivi team only, whatever the page did. « Enregistrer » connects and signs
/// in first and refuses a server that does not accept; « Envoyer un e-mail de test » sends one, saving nothing.
/// </summary>
internal sealed class EmailSettings(
    NotificationsDbContext db, EmailSettingsSource source, IEmailTransport transport, ISignedInPerson person, IOptions<EmailOptions> options,
    IStringLocalizer<Pages.EmailText> text, TimeProvider clock)
{
    private string Team => person.Account is { IsSuperAdmin: true } account ? account.Email : throw new UnauthorizedAccessException();

    public async Task<EmailSettingsView> ReadAsync(CancellationToken cancellationToken = default)
    {
        _ = Team;
        var fake = string.Equals(options.Value.Provider, "Fake", StringComparison.Ordinal);
        if (source.Server is { } server)
        {
            return new EmailSettingsView(fake, EmailSource.Server, server.Host, server.Port, server.UserName, server.From, server.Password is not null, null, null);
        }

        var row = await db.EmailSettings.AsNoTracking().SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return row is null
            ? new EmailSettingsView(fake, EmailSource.None, null, 587, null, null, false, null, null)
            : new EmailSettingsView(fake, EmailSource.Console, row.Host, row.Port, row.UserName, row.From, source.Unprotect(row.Password) is not null, row.SavedAt, row.SavedBy);
    }

    public async Task<EmailResult> SaveAsync(EmailInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var team = Team;
        if (source.Server is not null)
        {
            return new EmailResult(EmailOutcome.ServerSet);
        }

        var row = await db.EmailSettings.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var (outcome, settings) = Resolve(input, row);
        if (settings is null)
        {
            return new EmailResult(outcome);
        }

        try
        {
            await transport.CheckAsync(settings, cancellationToken).ConfigureAwait(false);
        }
        catch (SmtpFailedException failed)
        {
            return new EmailResult(EmailOutcome.Failed, failed.Failure);
        }

        row ??= db.EmailSettings.Add(new EmailSettingsRow { Host = "", From = "", SavedBy = "" }).Entity;
        (row.Host, row.Port, row.UserName, row.From, row.SavedAt, row.SavedBy) = (settings.Host, settings.Port, settings.UserName, settings.From, clock.GetUtcNow(), team);
        row.Password = settings.Password is null ? null : source.Protect(settings.Password);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        source.Forget();
        return new EmailResult(EmailOutcome.Done);
    }

    /// <summary>Sends a test e-mail with the values typed, or with the server's configuration when it sets them; saves nothing.</summary>
    public async Task<EmailResult> TestAsync(EmailInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        _ = Team;
        if (Address(input.To) is not { } to)
        {
            return new EmailResult(EmailOutcome.ToInvalid);
        }

        var settings = source.Server;
        if (settings is null)
        {
            var row = await db.EmailSettings.AsNoTracking().SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            (var outcome, settings) = Resolve(input, row);
            if (settings is null)
            {
                return new EmailResult(outcome);
            }
        }

        try
        {
            await transport.SendAsync(settings, new EmailMessage(to, text["TestSubject"], text["TestBody", settings.Host]), cancellationToken).ConfigureAwait(false);
            return new EmailResult(EmailOutcome.Done);
        }
        catch (SmtpFailedException failed)
        {
            return new EmailResult(EmailOutcome.Failed, failed.Failure);
        }
    }

    private (EmailOutcome Outcome, SmtpSettings? Settings) Resolve(EmailInput input, EmailSettingsRow? row)
    {
        var host = input.Host?.Trim() ?? "";
        if (host.Length is 0 or > EmailSettingsRow.HostMaxLength || Uri.CheckHostName(host) == UriHostNameType.Unknown)
        {
            return (EmailOutcome.HostInvalid, null);
        }

        if (!int.TryParse(input.Port?.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var port) || port is < 1 or > 65535)
        {
            return (EmailOutcome.PortInvalid, null);
        }

        var from = input.From?.Trim() ?? "";
        if (from.Length > EmailSettingsRow.TextMaxLength || !MailboxAddress.TryParse(from, out var mailbox) || !mailbox.Address.Contains('@', StringComparison.Ordinal))
        {
            return (EmailOutcome.FromInvalid, null);
        }

        var user = input.UserName?.Trim() is { Length: > 0 } typed ? typed[..Math.Min(typed.Length, EmailSettingsRow.TextMaxLength)] : null;
        var password = input.Password is { Length: > 0 } newPassword ? newPassword : source.Unprotect(row?.Password);
        if (user is not null && password is null)
        {
            return (EmailOutcome.PasswordMissing, null);
        }

        return (EmailOutcome.Done, new SmtpSettings(host, port, user, user is null ? null : password, from));
    }

    private static string? Address(string? typed) =>
        typed?.Trim() is { Length: > 0 and <= EmailSettingsRow.TextMaxLength } address && MailboxAddress.TryParse(address, out var mailbox)
        && mailbox.Address.Contains('@', StringComparison.Ordinal) ? mailbox.Address : null;
}
