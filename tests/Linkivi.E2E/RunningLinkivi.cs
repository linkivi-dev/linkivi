using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(Linkivi.E2E.RunningLinkivi))]

namespace Linkivi.E2E;

/// <summary>
/// Linkivi served over real HTTP on a free port, with a throw-away PostgreSQL 19, and a headless Chromium.
/// </summary>
public sealed class RunningLinkivi : IAsyncLifetime
{
    private readonly PostgreSqlContainer postgres = new PostgreSqlBuilder("postgres:19").Build();
    private WebApplicationFactory<Program>? host;
    private IPlaywright? playwright;

    public Uri BaseAddress { get; private set; } = null!;

    public IBrowser Browser { get; private set; } = null!;

    public static string CapturesFolder { get; } = Path.Combine(AppContext.BaseDirectory, "captures");

    public async ValueTask InitializeAsync()
    {
        await postgres.StartAsync();
        host = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:Linkivi", postgres.GetConnectionString()));
        host.UseKestrel(0);
        host.StartServer();
        var address = host.Services.GetRequiredService<IServer>().Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.First();
        BaseAddress = new Uri(address.Replace("[::]", "localhost", StringComparison.Ordinal));

        playwright = await Playwright.CreateAsync();
        Browser = await playwright.Chromium.LaunchAsync(new()
        {
            ExecutablePath = Environment.GetEnvironmentVariable("LINKIVI_E2E_CHROMIUM"),
        });
        Directory.CreateDirectory(CapturesFolder);
    }

    public async ValueTask DisposeAsync()
    {
        if (Browser is not null)
        {
            await Browser.DisposeAsync();
        }

        playwright?.Dispose();
        if (host is not null)
        {
            await host.DisposeAsync();
        }

        await postgres.DisposeAsync();
    }

    public async Task<IPage> NewPageAsync(string locale)
    {
        var context = await Browser.NewContextAsync(new() { Locale = locale, BaseURL = BaseAddress.ToString() });
        return await context.NewPageAsync();
    }
}
