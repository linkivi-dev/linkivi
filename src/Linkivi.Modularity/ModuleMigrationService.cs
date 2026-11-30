using Microsoft.Extensions.Hosting;

namespace Linkivi.Modularity;

/// <summary>
/// Applies the modules' migrations when the server starts, before any other start-up work that
/// reads the database. Registered first, so it runs first.
/// </summary>
public sealed class ModuleMigrationService(IServiceProvider services) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => services.MigrateModulesAsync(cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
