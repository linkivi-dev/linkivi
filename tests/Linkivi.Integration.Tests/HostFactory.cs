using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Linkivi.Integration.Tests;

/// <summary>The real host, pointed at the given PostgreSQL database.</summary>
public sealed class HostFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:Linkivi", connectionString);
}
