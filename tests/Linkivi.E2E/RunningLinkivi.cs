using System.IO.Compression;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using System.Text.RegularExpressions;
using Linkivi.Notifications;
using Microsoft.Playwright;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(Linkivi.E2E.RunningLinkivi))]

namespace Linkivi.E2E;

/// <summary>
/// Linkivi served over real HTTP on a free port, with a throw-away PostgreSQL 19, and a headless Chromium.
/// </summary>
public sealed partial class RunningLinkivi : IAsyncLifetime
{
    private readonly PostgreSqlContainer postgres = new PostgreSqlBuilder("postgres:19").Build();
    private WebApplicationFactory<Program>? host;
    private IPlaywright? playwright;
    private readonly string mediaRoot = Path.Combine(Path.GetTempPath(), "linkivi-e2e", Guid.NewGuid().ToString("N"));

    /// <summary>The Linkivi team, on the platform's console.</summary>
    public const string TeamEmail = "equipe@linkivi.test";

    /// <summary>For a second Linkivi beside the shared one, which holds the usual port.</summary>
    public bool OnAnotherPort { get; init; }

    public Uri BaseAddress { get; private set; } = null!;

    public IBrowser Browser { get; private set; } = null!;

    public IServiceProvider Services => host!.Services;

    public static string CapturesFolder { get; } = Path.Combine(AppContext.BaseDirectory, "captures");

    public async ValueTask InitializeAsync()
    {
        await postgres.StartAsync();
        Directory.CreateDirectory(mediaRoot);
        var apk = Path.Combine(mediaRoot, "Linkivi.apk");
        await using (var zip = new ZipArchive(File.Create(apk), ZipArchiveMode.Create))
        {
            await using (var version = new StreamWriter(zip.CreateEntry("assets/version.txt").Open()))
            {
                await version.WriteAsync("1.0.1042");
            }

            await using var filler = zip.CreateEntry("classes.dex", CompressionLevel.NoCompression).Open();
            await filler.WriteAsync(new byte[2 * 1024 * 1024]);
        }

        var raspberryPi = Directory.CreateDirectory(Path.Combine(mediaRoot, "raspberrypi")).FullName;
        await File.WriteAllBytesAsync(Path.Combine(raspberryPi, "linkivi-player_1.0.7_all.deb"), new byte[2048]);
        host = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b => b
                .UseSetting("ConnectionStrings:Linkivi", postgres.GetConnectionString())
                .UseSetting("Platform:PostsPerMinute", "1000")
                .UseSetting("Player:PairingPollSeconds", "1")
                .UseSetting("Player:HeartbeatSeconds", "2")
                .UseSetting("Player:OfflineAfterSeconds", "5")
                .UseSetting("Media:Root", mediaRoot)
                .UseSetting("Media:Converter", "Fake").UseSetting("Media:ObjectStore", "Fake")
                .UseSetting("Feeds:Source", "Fake").UseSetting("Weather:Source", "Fake").UseSetting("Canva:Source", "Fake").UseSetting("Canva:FollowMinutes", "0").UseSetting("Google:Source", "Fake").UseSetting("Google:FollowMinutes", "0").UseSetting("Immich:Source", "Fake").UseSetting("Immich:FollowMinutes", "0").UseSetting("Integrations:Source", "Fake").UseSetting("Billing:Source", "Fake").UseSetting("Monitoring:Source", "Fake").UseSetting("Monitoring:Watch", "false")
                .UseSetting("Plans:NewAccounts", "Essential")
                .UseSetting("Platform:ContactEmail", "contact@linkivi.test")
                .UseSetting("Platform:SuperAdmin:Email", TeamEmail).UseSetting("Platform:SuperAdmin:Password", AccountJourneys.Password)
                .UseSetting("Platform:SuperAdmin:Name", "Équipe Linkivi").UseSetting("Platform:SuperAdmin:Language", "fr")
                .UseSetting("Android:Apk", apk)
                .UseSetting("RaspberryPi:Folder", raspberryPi));
        if (OnAnotherPort)
        {
            host = host.WithWebHostBuilder(b => b.UseSetting("urls", "http://127.0.0.1:0"));
        }

        host.UseKestrel(0);
        host.StartServer();
        var address = host.Services.GetRequiredService<IServer>().Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.First();
        BaseAddress = new Uri(address.Replace("[::]", "localhost", StringComparison.Ordinal).Replace("127.0.0.1", "localhost", StringComparison.Ordinal));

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
        if (Directory.Exists(mediaRoot))
        {
            Directory.Delete(mediaRoot, recursive: true);
        }
    }

    /// <summary>A click made before the scripts of a page ran is lost, or loads the page again: clicks wait for them, as a person would.</summary>
    private const string ClicksWaitForTheScripts = """
        {
          const wait = new CSSStyleSheet();
          wait.replaceSync("* { pointer-events: none !important; }");
          document.adoptedStyleSheets.push(wait);
          document.addEventListener("DOMContentLoaded", () => {
            document.adoptedStyleSheets = document.adoptedStyleSheets.filter((sheet) => sheet !== wait);
          });
        }
        """;

    public async Task<IPage> NewPageAsync(string locale)
    {
        var context = await Browser.NewContextAsync(new() { Locale = locale, BaseURL = BaseAddress.ToString() });
        await context.AddInitScriptAsync(ClicksWaitForTheScripts);
        return await context.NewPageAsync();
    }

    /// <summary>The link of the last e-mail sent to this address, kept by the fake e-mail provider.</summary>
    public string LastLinkTo(string email)
    {
        var message = Services.GetRequiredService<FakeEmailOutbox>().LastTo(email)
            ?? throw new InvalidOperationException($"No e-mail to {email}.");
        return Link().Match(message.TextBody).Value;
    }

    /// <summary>Puts the company of this account in an offer, as the platform's console will (facturation.md, rule 6).</summary>
    public async Task GiveOfferAsync(string email, string plan)
    {
        await using var connection = new Npgsql.NpgsqlConnection(postgres.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new Npgsql.NpgsqlCommand(
            """
            UPDATE organizations.organizations o SET plan = @plan
            FROM organizations.memberships m JOIN accounts."AspNetUsers" u ON u.id = m.account_id
            WHERE m.organization_id = o.id AND u.normalized_email = upper(@email)
            """, connection);
        command.Parameters.AddWithValue("plan", plan);
        command.Parameters.AddWithValue("email", email);
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }

    /// <summary>Puts the company of this account in Free, ending in <paramref name="left"/>, or suspended at its end when <paramref name="left"/> is not positive (facturation.md, rules 2 and 4).</summary>
    public async Task GiveFreeAsync(string email, TimeSpan left)
    {
        await using var connection = new Npgsql.NpgsqlConnection(postgres.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new Npgsql.NpgsqlCommand(
            """
            UPDATE organizations.organizations o SET plan = 'Free', free_ends_at = now() + @left,
              suspension = CASE WHEN @left > interval '0' THEN 'None' ELSE 'FreeEnded' END,
              suspended_at = CASE WHEN @left > interval '0' THEN NULL ELSE now() END
            FROM organizations.memberships m JOIN accounts."AspNetUsers" u ON u.id = m.account_id
            WHERE m.organization_id = o.id AND u.normalized_email = upper(@email)
            """, connection);
        command.Parameters.AddWithValue("left", left);
        command.Parameters.AddWithValue("email", email);
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }
    /// <summary>The library of the company of this account as if its first media had this weight.</summary>
    public async Task FillLibraryAsync(string email, long bytes)
    {
        await using var connection = new Npgsql.NpgsqlConnection(postgres.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new Npgsql.NpgsqlCommand(
            """
            UPDATE media.items SET size = @bytes WHERE id = (
              SELECT i.id FROM media.items i JOIN organizations.memberships m ON m.organization_id = i.organization_id
              JOIN accounts."AspNetUsers" u ON u.id = m.account_id WHERE u.normalized_email = upper(@email) ORDER BY i.created_at LIMIT 1)
            """, connection);
        command.Parameters.AddWithValue("bytes", bytes);
        command.Parameters.AddWithValue("email", email);
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }

    public static Task CaptureAsync(IPage page, string name) =>
        page.ScreenshotAsync(new() { Path = Path.Combine(CapturesFolder, name + ".png"), FullPage = true });

    /// <summary>
    /// Checks that the page fits a 375 px phone without sideways scrolling, once its style sheets are applied:
    /// a busy machine can run the check before they load, when the page is still unstyled.
    /// </summary>
    public static async Task AssertFitsAPhoneAsync(IPage page)
    {
        await page.WaitForLoadStateAsync(LoadState.Load);
        var width = await page.EvaluateAsync<int>("document.documentElement.scrollWidth");
        var wide = width <= 375 ? "" : await page.EvaluateAsync<string>(
            "Array.from(document.querySelectorAll('*')).filter(e => e.getBoundingClientRect().right > 376).map(e => e.tagName + '.' + e.className + ':' + Math.round(e.getBoundingClientRect().right)).slice(0, 15).join(' | ')");
        Assert.True(width <= 375, $"The page is {width} px wide. {wide}");
    }

    /// <summary>
    /// Checks that the page has no sideways scrolling in its window, waiting up to 5 seconds for the layout to settle:
    /// on a busy machine the first check can come before the style sheets are applied.
    /// </summary>
    public static async Task AssertFitsTheWindowAsync(IPage page)
    {
        try
        {
            await page.WaitForFunctionAsync("document.documentElement.scrollWidth <= window.innerWidth", null, new() { Timeout = 5_000 });
        }
        catch (System.TimeoutException)
        {
            var wide = await page.EvaluateAsync<string>(
                "Array.from(document.querySelectorAll('*')).filter(e => e.getBoundingClientRect().right > window.innerWidth + 1).map(e => e.tagName + '.' + e.className + ':' + Math.round(e.getBoundingClientRect().right)).slice(0, 15).join(' | ')");
            Assert.Fail($"The page is wider than its window. {wide}");
        }
    }

    [GeneratedRegex(@"https?://\S+")]
    private static partial Regex Link();
}
