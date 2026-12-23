using Linkivi.Modularity;
using Linkivi.Notifications.Contracts;
using Linkivi.Notifications.Settings;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Linkivi.Notifications;

/// <summary>
/// E-mails. The SMTP server is set in Console › E-mails (administration.md, rule 21; ADR 0040), or in the server's configuration in
/// rescue. <c>Email:Provider</c> « Fake » keeps every e-mail in memory, for tests, demo and local work.
/// </summary>
public sealed class NotificationsModule : IModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(EmailOptions.Section);
        services.Configure<EmailOptions>(section);
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<NotificationsDbContext>();
        services.AddSingleton<EmailSettingsSource>();
        services.AddScoped<EmailSettings>();
        services.AddSingleton<EmailJournal>();
        services.AddSingleton<IEmailPulse>(sp => sp.GetRequiredService<EmailJournal>());
        switch (section.GetValue<string>(nameof(EmailOptions.Provider)) ?? "Smtp")
        {
            case "Smtp":
                services.AddSingleton<IEmailTransport, MailKitTransport>();
                services.AddSingleton<SmtpEmailSender>();
                services.AddSingleton<EmailQueue>();
                services.AddSingleton<IEmailSender>(sp => sp.GetRequiredService<EmailQueue>());
                services.AddHostedService<EmailQueueWorker>();
                break;
            case "Fake":
                services.AddSingleton<FakeEmailOutbox>();
                services.AddSingleton<IEmailSender>(sp => sp.GetRequiredService<FakeEmailOutbox>());
                services.AddSingleton<IEmailTransport, FakeTransport>();
                break;
            case var other:
                throw new InvalidOperationException($"Email:Provider '{other}' is unknown: use 'Smtp' or 'Fake'.");
        }
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
    }
}
