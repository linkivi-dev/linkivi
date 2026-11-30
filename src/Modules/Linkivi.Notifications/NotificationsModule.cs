using Linkivi.Modularity;
using Linkivi.Notifications.Contracts;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Notifications;

public sealed class NotificationsModule : IModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(EmailOptions.Section);
        services.Configure<EmailOptions>(section);
        var provider = section.GetValue<string>(nameof(EmailOptions.Provider)) ?? "Fake";
        switch (provider)
        {
            case "Smtp":
                services.AddSingleton<IEmailSender, SmtpEmailSender>();
                break;
            case "Fake":
                services.AddSingleton<FakeEmailOutbox>();
                services.AddSingleton<IEmailSender>(sp => sp.GetRequiredService<FakeEmailOutbox>());
                break;
            default:
                throw new InvalidOperationException($"Email:Provider '{provider}' is unknown: use 'Smtp' or 'Fake'.");
        }
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
    }
}
