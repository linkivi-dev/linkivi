namespace Linkivi.Notifications.Settings;

/// <summary>
/// The SMTP server set in Console › E-mails (administration.md, rule 21; ADR 0040): a setting of the platform, one row, no organization.
/// </summary>
internal sealed class EmailSettingsRow
{
    public const int SingleId = 1;

    public const int HostMaxLength = 253;

    public const int TextMaxLength = 320;

    public int Id { get; set; } = SingleId;

    public required string Host { get; set; }

    public int Port { get; set; }

    public string? UserName { get; set; }

    /// <summary>Protected by ASP.NET Data Protection: never shown nor written to a log.</summary>
    public string? Password { get; set; }

    /// <summary>« Linkivi &lt;no-reply@example.com&gt; ».</summary>
    public required string From { get; set; }

    public DateTimeOffset SavedAt { get; set; }

    /// <summary>The e-mail of the Linkivi team's account that saved it.</summary>
    public required string SavedBy { get; set; }
}

/// <summary>What sending uses: the server's configuration, else the console's.</summary>
internal sealed record SmtpSettings(string Host, int Port, string? UserName, string? Password, string From);
