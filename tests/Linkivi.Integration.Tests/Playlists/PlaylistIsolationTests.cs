using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Modularity;
using Linkivi.Playlists;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>The playlists of an organization stay in it: pages, posts and database (rule 2 of organisations.md).</summary>
public class PlaylistIsolationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Another_organization_neither_lists_reads_changes_publishes_nor_deletes_a_playlist()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("claire@horizon-sa.test", "Horizon SA"));
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("paul@atlas.test", "Atlas"));
        var claire = await host.SignedInClientAsync("claire@horizon-sa.test");
        var images = await ImagesAsync(host, claire, horizon, "Façade");
        var id = await CreateAsync(claire, "Bienvenue");
        await AddAsync(claire, id, await VersionAsync(host, horizon, id), images);
        var version = await VersionAsync(host, horizon, id);
        var paul = await host.SignedInClientAsync("paul@atlas.test");
        var paulImages = await ImagesAsync(host, paul, atlas, "Hall");
        var content = (await ItemsAsync(host, horizon, id))[0].Id;

        var list = await PageAsync(paul, "/playlists");
        var page = await PageAsync(paul, $"/playlists/{id}");
        var added = await AddAsync(paul, id, version, paulImages);
        var published = await PublishAsync(paul, id, version);
        var removed = await ActAsync(paul, id, content, version, "remove");
        var deleted = await PostAsync(paul, $"/playlists/{id}?delete=true", "delete-playlist");
        var foreignImage = await TextAsync(await AddAsync(claire, id, version, paulImages));

        Assert.DoesNotContain("Bienvenue", list, StringComparison.Ordinal);
        Assert.Contains("Cette liste n'existe plus", page, StringComparison.Ordinal);
        Assert.All(new[] { added, published, removed, deleted }, r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        Assert.Contains("Cochez au moins une image.", foreignImage, StringComparison.Ordinal);
        Assert.Equal(images, (await ItemsAsync(host, horizon, id)).Select(MediaOf));
        Assert.Null((await PlaylistAsync(host, horizon, id)).PublishedRevision);
        Assert.Empty(await InPlaylistsAsync(host, atlas, db => db.Playlists.ToListAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task The_playlists_context_cannot_write_a_row_of_another_organization()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("claire@horizon-sa.test", "Horizon SA"));
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("paul@atlas.test", "Atlas"));
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(horizon);
        var db = scope.ServiceProvider.GetRequiredService<PlaylistsDbContext>();

        db.Playlists.Add(new Playlist { Id = Guid.CreateVersion7(), OrganizationId = atlas, Name = "Hall" });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
        Assert.Contains("another organization", error.Message, StringComparison.Ordinal);
    }
}
