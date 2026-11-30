using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Media;
using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Media;

/// <summary>The media of an organization stay in it: pages, files and database (rule 2 of organisations.md, rule 7 of medias.md).</summary>
public class MediaIsolationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Another_organization_neither_lists_reads_renames_nor_deletes_a_media()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("claire@horizon-sa.test", "Horizon SA"));
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("paul@atlas.test", "Atlas"));
        await ImportAsync(await host.SignedInClientAsync("claire@horizon-sa.test"), ("Façade.jpg", Jpeg(20, 10)));
        var item = await InMediaAsync(host, horizon, db => db.Items.SingleAsync(TestContext.Current.CancellationToken));
        var paul = await host.SignedInClientAsync("paul@atlas.test");
        var token = await AccountsHost.FormTokenAsync(paul, "/media");

        var library = await PageAsync(paul, "/media");
        var dialog = await PageAsync(paul, $"/media?open={item.Id}");
        var file = await paul.GetAsync(new Uri($"/media/{item.Id}", UriKind.Relative), TestContext.Current.CancellationToken);
        var thumbnail = await paul.GetAsync(new Uri($"/media/{item.Id}/thumbnail", UriKind.Relative), TestContext.Current.CancellationToken);
        var deleted = await paul.PostAsync(new Uri($"/media?delete={item.Id}", UriKind.Relative), new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["_handler"] = "delete-media",
            ["__RequestVerificationToken"] = token,
        }), TestContext.Current.CancellationToken);

        Assert.DoesNotContain("Façade", library, StringComparison.Ordinal);
        Assert.Contains("Ce média n'existe plus.", dialog, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, file.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, thumbnail.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, deleted.StatusCode);
        Assert.Empty(await InMediaAsync(host, atlas, db => db.Items.ToListAsync(TestContext.Current.CancellationToken)));
        Assert.Single(await InMediaAsync(host, horizon, db => db.Items.ToListAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task The_media_context_cannot_write_a_row_of_another_organization()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("claire@horizon-sa.test", "Horizon SA"));
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("paul@atlas.test", "Atlas"));
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(horizon);
        var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();

        db.Items.Add(new MediaItem { Id = Guid.CreateVersion7(), OrganizationId = atlas, Name = "Hall", ContentType = "image/png", Extension = ".png" });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
        Assert.Contains("another organization", error.Message, StringComparison.Ordinal);
    }
}
