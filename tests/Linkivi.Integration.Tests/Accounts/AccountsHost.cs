using System.Text.RegularExpressions;
using Linkivi.Notifications;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Integration.Tests.Accounts;

/// <summary>The real host on its own database, with helpers to act as if answering a request.</summary>
internal sealed partial class AccountsHost(string connectionString, params (string Key, string Value)[] settings)
    : IAsyncDisposable
{
    private readonly HostFactory factory = new(connectionString);
    private WebApplicationFactory<Program>? configured;

    private WebApplicationFactory<Program> Factory => configured ??= factory.WithWebHostBuilder(b =>
    {
        foreach (var (key, value) in settings)
        {
            b.UseSetting(key, value);
        }
    });

    public FakeEmailOutbox Outbox => Factory.Services.GetRequiredService<FakeEmailOutbox>();

    /// <summary>A scope with a request in progress, as the pages have.</summary>
    public AsyncServiceScope Request()
    {
        var scope = Factory.Services.CreateAsyncScope();
        var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        http.Request.Scheme = "https";
        http.Request.Host = new HostString("linkivi.test");
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = http;
        return scope;
    }

    /// <summary>The account id and code of the last link e-mailed to this address.</summary>
    public (Guid Account, string Code) LastLinkTo(string email)
    {
        var message = Outbox.LastTo(email) ?? throw new InvalidOperationException($"No e-mail to {email}.");
        var link = new Uri(Link().Match(message.TextBody).Value);
        var query = QueryHelpers.ParseQuery(link.Query);
        return (Guid.Parse(query["account"]!), query["code"]!);
    }

    public async ValueTask DisposeAsync()
    {
        if (configured is not null)
        {
            await configured.DisposeAsync();
        }

        await factory.DisposeAsync();
    }

    [GeneratedRegex(@"https://\S+")]
    private static partial Regex Link();
}
