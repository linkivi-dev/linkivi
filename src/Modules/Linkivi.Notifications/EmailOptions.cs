namespace Linkivi.Notifications;

/// <summary>
/// Server configuration of e-mail sending (section <c>Email</c>). The SMTP server is set in Console › E-mails; <c>Email:Smtp:Host</c>
/// here wins over it, in rescue (administration.md, rule 21).
/// </summary>
public sealed class EmailOptions
{
    public const string Section = "Email";

    /// <summary>« Smtp » (the default) on a server, « Fake » for tests, demo and local work.</summary>
    public string Provider { get; set; } = "Smtp";

    public string From { get; set; } = "Linkivi <no-reply@localhost>";

    public SmtpOptions Smtp { get; set; } = new();
}

public sealed class SmtpOptions
{
    public string Host { get; set; } = "";

    public int Port { get; set; } = 587;

    public string UserName { get; set; } = "";

    public string Password { get; set; } = "";
}
