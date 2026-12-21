using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Media.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Media;

/// <summary>An import that cannot write its files leaves neither a row nor a file behind; a page needs a current organization.</summary>
public class MediaStorageFailureTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task A_full_disk_refuses_the_image_and_leaves_no_row()
    {
        var storage = new FailingStorage(new IOException("Disk full."));
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync()) { Services = s => s.AddSingleton<IMediaStorage>(storage) };
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));

        var page = await TextAsync(await ImportAsync(await host.SignedInClientAsync(Owner), ("Hall.png", Png(30, 50))));

        Assert.Contains("Import impossible pour le moment", page, StringComparison.Ordinal);
        Assert.Empty(await InMediaAsync(host, horizon, db => db.Items.ToListAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(2, storage.Deleted.Count);
    }

    [Fact]
    public async Task An_import_cancelled_while_writing_leaves_no_row()
    {
        var storage = new FailingStorage(new OperationCanceledException());
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync()) { Services = s => s.AddSingleton<IMediaStorage>(storage) };
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);

        try
        {
            using var response = await ImportAsync(owner, ("Hall.png", Png(30, 50)));
        }
        catch (Exception error) when (error is OperationCanceledException or HttpRequestException)
        {
        }

        Assert.Empty(await InMediaAsync(host, horizon, db => db.Items.ToListAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(2, storage.Deleted.Count);
    }

    [Fact]
    public async Task A_person_without_a_current_organization_is_sent_to_the_organizations()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, claire);
        var client = await host.SignedInClientAsync(Owner);
        await InAsync(host, horizon, db => db.Memberships.Where(m => m.AccountId == claire)
            .ExecuteUpdateAsync(u => u.SetProperty(m => m.IsActive, false), TestContext.Current.CancellationToken));

        var response = await client.GetAsync(new Uri("/media", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/organizations", response.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
    }

    private sealed class FailingStorage(Exception failure) : IMediaStorage
    {
        public List<string> Deleted { get; } = [];

        public Task WriteAsync(string key, Stream content, CancellationToken cancellationToken = default) => Task.FromException(failure);

        public string WorkFolder { get; } = Directory.CreateTempSubdirectory("linkivi-work").FullName;

        public Task MoveInAsync(string key, string file, CancellationToken cancellationToken = default) => Task.FromException(failure);

        public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default) => Task.FromResult<Stream?>(null);

        public Task<Uri?> LinkAsync(string key, string contentType, string? downloadName = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<Uri?>(null);

        public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
        {
            Deleted.Add(key);
            return Task.CompletedTask;
        }

        public Task DeleteOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public string? LocalFile(string key) => null;
    }
}
