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

        if (Services is { } services)
        {
            b.ConfigureServices(services);
        }
    });

    /// <summary>Services to add or replace before the host starts (fake providers of a test).</summary>
    public Action<IServiceCollection>? Services { get; init; }

    /// <summary>Where this host keeps the media files.</summary>
    public string MediaRoot => factory.MediaRoot;

    public FakeEmailOutbox Outbox => Factory.Services.GetRequiredService<FakeEmailOutbox>();

    /// <summary>A singleton of the running host (a fake provider, to see what it was asked).</summary>
    public T Service<T>() where T : notnull => Factory.Services.GetRequiredService<T>();

    public HttpClient CreateClient() =>
        Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    /// <summary>Creates a verified account with its organization; returns the account id.</summary>
    public async Task<Guid> VerifiedAccountAsync(string email, string organization)
    {
        await using var scope = Request();
        var accounts = scope.ServiceProvider.GetRequiredService<Linkivi.Accounts.AccountService>();
        await accounts.SignUpAsync(SignUpTests.Claire(email, organization));
        var (account, code) = LastLinkTo(email);
        await accounts.ConfirmEmailAndSignInAsync(account, code);
        return account;
    }

    /// <summary>A browser-like client signed in through the real sign-in form.</summary>
    public async Task<HttpClient> SignedInClientAsync(string email)
    {
        var client = CreateClient();
        var form = await FormTokenAsync(client, "/login");
        var response = await client.PostAsync(new Uri("/login", UriKind.Relative), new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["_handler"] = "login",
            ["__RequestVerificationToken"] = form,
            ["Input.Email"] = email,
            ["Input.Password"] = "horizon-2026",
        }));
        if (response.StatusCode != System.Net.HttpStatusCode.Redirect)
        {
            throw new InvalidOperationException($"Sign-in failed: {response.StatusCode}.");
        }

        return client;
    }

    /// <summary>The anti-forgery token of the first form on the page.</summary>
    public static async Task<string> FormTokenAsync(HttpClient client, string path)
    {
        var html = await client.GetStringAsync(new Uri(path, UriKind.Relative));
        return Token().Match(html).Groups[1].Value;
    }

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

    /// <summary>The address of the last invitation link e-mailed to this address, ready to open.</summary>
    public string LastInvitationTo(string email)
    {
        var message = Outbox.LastTo(email) ?? throw new InvalidOperationException($"No e-mail to {email}.");
        return new Uri(InvitationLink().Match(message.TextBody).Value).PathAndQuery;
    }

    public async ValueTask DisposeAsync()
    {
        if (configured is not null)
        {
            await configured.DisposeAsync();
        }

        await factory.DisposeAsync();
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex Token();

    [GeneratedRegex(@"https://\S+")]
    private static partial Regex Link();

    [GeneratedRegex(@"https?://\S+/invitation\?\S+")]
    private static partial Regex InvitationLink();
}
