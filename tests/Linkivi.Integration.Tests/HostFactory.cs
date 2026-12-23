using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Linkivi.Integration.Tests;

/// <summary>The real host, pointed at the given PostgreSQL database, with its media files in a folder of its own.</summary>
public sealed class HostFactory(string connectionString) : WebApplicationFactory<Program>
{
    /// <summary>Deleted with the host: no test leaves a file behind.</summary>
    public string MediaRoot { get; } = Path.Combine(Path.GetTempPath(), "linkivi-tests", Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:Linkivi", connectionString).UseSetting("Media:Root", MediaRoot).UseSetting("Media:Converter", "Fake").UseSetting("Media:ObjectStore", "Fake").UseSetting("Feeds:Source", "Fake").UseSetting("Weather:Source", "Fake").UseSetting("Canva:Source", "Fake").UseSetting("Canva:FollowMinutes", "0").UseSetting("Google:Source", "Fake").UseSetting("Google:FollowMinutes", "0").UseSetting("Immich:Source", "Fake").UseSetting("Immich:FollowMinutes", "0").UseSetting("Integrations:Source", "Fake").UseSetting("Billing:Source", "Fake").UseSetting("Monitoring:Source", "Fake").UseSetting("Monitoring:Watch", "false")
            .UseSetting("Plans:NewAccounts", "Essential");

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (Directory.Exists(MediaRoot))
        {
            Directory.Delete(MediaRoot, recursive: true);
        }
    }
}
